-- One-time setup per PostgreSQL server (run as a superuser), before the first migration.
-- Passwords are set outside source control, for example:  alter role app_user password '...';

-- Owns the tables and runs migrations. Not used by the running API.
create role keystone_owner login;

-- The API's role: not the table owner and no BYPASSRLS, so every RLS policy applies to it.
create role app_user login nobypassrls;

create database keystone owner keystone_owner;
