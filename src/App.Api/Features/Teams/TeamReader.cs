using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Teams;

/// <summary>Reads the Teams screen in five queries, whatever the number of teams (no query per team).</summary>
internal static class TeamReader
{
    public static async Task<TeamsResponse> ReadAsync(KeystoneDbContext database, MonthKey currentMonth, CancellationToken cancellationToken)
    {
        var teams = await database.Teams.AsNoTracking()
            .OrderBy(team => team.Name)
            .Select(team => new { team.Id, team.Name })
            .ToListAsync(cancellationToken);
        var pods = await database.Pods.AsNoTracking()
            .OrderBy(pod => pod.Name)
            .Select(pod => new { pod.Id, pod.TeamId, pod.Name })
            .ToListAsync(cancellationToken);
        var teamChanges = (await database.TeamWeeklyOff.AsNoTracking().ToListAsync(cancellationToken))
            .ToLookup(row => row.TeamId, ToDomain);
        var companyChanges = await CompanyChangesAsync(database, cancellationToken);
        var firstDay = currentMonth.FirstDay;
        var membersByPod = (await database.Roster.AsNoTracking()
                .Where(line => line.PodId != null && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
                .Join(database.Members, line => line.MemberId, member => member.Id, (line, member) => new
                {
                    line.PodId,
                    member.Id,
                    member.Name,
                    Designation = database.Designations.Where(designation => designation.Id == member.DesignationId)
                        .Select(designation => designation.Name)
                        .FirstOrDefault(),
                })
                .ToListAsync(cancellationToken))
            .ToLookup(row => row.PodId!.Value);
        var podsByTeam = pods.ToLookup(pod => pod.TeamId, pod => new PodResponse(
            pod.Id,
            pod.Name,
            membersByPod[pod.Id]
                .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(row => new PodMemberResponse(row.Id, row.Name, row.Designation))
                .ToList()));

        var result = teams.Select(team =>
        {
            var changes = teamChanges[team.Id].ToList();
            var current = TeamWeeklyOffSchedule.ChangeFor(currentMonth, changes);
            var upcoming = changes
                .Where(change => change.FromMonth > currentMonth)
                .OrderBy(change => change.FromMonth)
                .Select(change => new TeamWeeklyOffChangeResponse(change.FromMonth.ToString(), change.Choice, change.Day))
                .ToList();
            return new TeamResponse(
                team.Id,
                team.Name,
                current?.Choice ?? TeamWeeklyOffChoice.CompanyDefault,
                TeamWeeklyOffSchedule.DayFor(currentMonth, changes, companyChanges),
                upcoming,
                podsByTeam[team.Id].ToList());
        }).ToList();

        return new TeamsResponse(currentMonth.ToString(), WeeklyOffSchedule.DayFor(currentMonth, companyChanges), result);
    }

    public static async Task<List<WeeklyOffChange>> CompanyChangesAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        (await database.CompanyWeeklyOff.AsNoTracking().ToListAsync(cancellationToken))
            .Select(row => new WeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.DayOfWeek))
            .ToList();

    public static TeamWeeklyOffChange ToDomain(TeamWeeklyOff row) =>
        new(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek);
}