# Design system

Requirement: REQ-PLAT-002. Status: agreed on 2026-12-15.

Every screen follows this page. Nobody should have to repeat these rules when a new component is built. The approved mock-up is the private canvas "Keystone look and feel" (December 2026). Where this page and the mock-up differ, this page wins.

## Look

Calm, clean business software: white space, soft greys, **one accent colour** (Indigo), and status colours used only for meaning. Light mode is built first. Dark mode is planned, so colours are always referenced as tokens and never as raw values.

## Stack

- Angular, **Spartan UI** (MIT licence, no licence key) and **Tailwind CSS**. Icons: **Lucide** via `@ng-icons/lucide`.
  - Spartan's behaviour layer (`@spartan-ng/brain`) is an npm package. Its styled components (the "helm" layer) are generated **into our repo** at `src/app/shared/helm` with `npx ng g @spartan-ng/cli:ui <name>`, so we own and can adjust them.
  - Drop-downs use Spartan's **native select**, so phones open their own picker.
  - PrimeNG was dropped on 16-Dec-2026: from version 22 it needs a paid or yearly-renewed licence key and shows an "Invalid PrimeUI License" banner without one.
- Tokens are defined **once**: as CSS variables in `src/styles/tokens.css`. `src/styles/spartan.css` points every Spartan colour name (`primary`, `input`, `ring`...) at one of our tokens. Components use Tailwind classes or Spartan components, never raw hex values, pixel font sizes or one-off shadows.
- When a new token is added to the Tailwind theme (for example a text size), also register it in `src/app/shared/helm/utils/src/lib/hlm.ts`. Otherwise the class merge can mistake it for a colour and drop a component's own colour.
- Each company can later set its own logo and accent colour. Code must read the accent from the `--color-accent-*` tokens, so a company's colour can replace Indigo at run time.

## Colour tokens

| Token | Value | Use |
|---|---|---|
| `accent` | `#4338CA` | Primary buttons, links, selected items, key figures |
| `accent-tint` | `#EEF2FF` | Selected background, avatars, "Invited" chip |
| `accent-dark` | `#312E81` | Text on `accent-tint` |
| `bg` | `#F7F8FA` | Page background |
| `surface` | `#FFFFFF` | Cards, panels, tables |
| `surface-subtle` | `#F9FAFB` | Table header, notes |
| `border` | `#EAECF0` | Card and row lines |
| `border-strong` | `#D0D5DD` | Inputs, secondary buttons |
| `text` | `#101828` | Main text |
| `text-secondary` | `#344054` | Labels, secondary button text |
| `text-muted` | `#475467` | Help text, captions (passes 4.5:1 on white) |
| `text-disabled` | `#98A2B3` | Disabled and "not applicable" only, never real information |
| `success` / `success-bg` | `#067647` / `#ECFDF3` | Active, done, on target |
| `warning` / `warning-bg` | `#B54708` / `#FFFAEB` | Needs attention, expired |
| `danger` / `danger-bg` | `#B42318` / `#FEF3F2` | Errors, destructive actions, sensitive permissions |
| `neutral-bg` | `#F2F4F7` | Inactive chip, search field |

Status colours always come with a word ("Active", "Expired"). Colour alone never carries meaning.

## Type

Font: **Inter** (400, 500, 600, 700).

| Style | Size / weight | Use |
|---|---|---|
| Page title | 24–26 / 700, letter-spacing −0.01em | One per page |
| Section | 18–20 / 600 | Card and section headings |
| Body | 15 / 400, line height 1.5 | Text |
| Label | 13 / 500 | Form labels, table header (12 / 600 in tables) |
| Caption | 12–13 / 400, `text-muted` | Help text |
| Money and numbers | `font-variant-numeric: tabular-nums`, right-aligned in tables | All figures |

Money is formatted by one shared pipe that uses the company's currency and grouping settings (default ₹ with Indian grouping, for example 1,25,000). Components never format money themselves.

## Shape and spacing

- Spacing follows a 4 px scale (Tailwind's default). Common gaps: 8, 12, 16, 24, 32.
- Radius: 10–12 px for buttons and inputs, 12–14 px for cards, full (pill) for chips.
- Borders instead of shadows. A shadow is used only for floating layers such as menus, dialogs and toasts.
- No gradients, no emoji, no coloured left-border cards.

## Components (use these, don't re-create them)

| Component | Rule |
|---|---|
| Primary button | Accent fill, white text, 44 px tall (48 px on phone forms). One per view. |
| Secondary button | White, `border-strong`, `text-secondary` |
| Text button | No border, accent text, for actions like "+ Add pod" |
| Danger button | White, red border and text. Destructive actions always confirm first. |
| Input | 44–48 px, `border-strong`, focused border 2 px accent. Label above, help text below. Error text in `danger`. |
| Status chip | Pill, 12–13 / 500, background plus text colour pair from the tokens |
| Stat card | Surface, border, caption label above a 22–24 / 600 tabular figure |
| List row (phone) | Avatar (initials on `accent-tint`), name 15 / 600, detail 13 muted, chip on the right, at least 44 px tall |
| Data table (desktop) | Surface with border and 14 px radius, `surface-subtle` header, row lines only, scrolls sideways inside its box |
| Card action | Every action that opens a change on a card is a secondary (outline) button, 44 px tall, at the card's top right or under its heading. Never mix link, ghost and outline styles for the same kind of action. |
| Row icon action | Rename and remove on a list row (a team, a pod) are 44 px pencil and bin icon buttons with an aria-label such as "Rename Pod A". |
| Icons | One outline icon set at 2 px stroke (Lucide), sized 18–22 px |

Shared pieces live in `src/app/shared/ui/` (page header, status chip, stat card, money pipe, empty state, confirm dialog). A new screen is built from these first.

## Layout

- **Phone first.** Every screen works at 390 px wide. Touch targets are at least 44 px.
- Phone: a page header, the content, and a bottom bar (Home, Plan, Team, More). Main actions sit at the bottom of the screen or in the header.
- Desktop: a left sidebar (with the company name and logo), a content area with a maximum width, the page title and actions on one row, and summary cards above tables.
- Wide tables become card lists on the phone, or scroll sideways inside their box.

## Words

- Plain words. Messages say what happened and what to do next, for example "Move the 3 people out of this group first."
- Names on screen come from `/specs/glossary.md`.
- Sentence case for titles and buttons ("Add member", not "Add Member").
- Action buttons are a verb plus what they change: "Edit details", "Change weekly off", "Change pay, position or pod", "Record leaving". Never a bare "Edit" or "Change", and never a noun on its own like "Leaving".

## Accessibility

- Text contrast at least 4.5:1. The tokens above already pass on white.
- Real `<button>`, `<a>`, `<label>` and `<input>` elements; `aria-label` on icon-only buttons.
- Visible focus ring (2 px accent) on every interactive element.

## How this is enforced

- Tokens live in one file. `npm run lint` runs ESLint, Stylelint and `scripts/check-design.mjs`, which rejects raw hex colours and Tailwind arbitrary values such as `text-[13px]` in our code under `src/app`. Spartan's generated `shared/helm` folder is skipped: its colours come through `spartan.css`.
- Shared UI components are used before anything new is built. A new shared component is added to `src/app/shared/ui/` and to the table above.
- Every UI pull request is checked against this page.
