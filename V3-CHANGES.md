# V3 changes

Agreed with the owner in November 2026. Items are built one at a time, in the order below unless you pick another. Tick an item's box when it's done.

| # | Change | Price | Done |
|---|---|---|---|
| 6 | "Ραντεβού" garbled by browser translation | free | [x] |
| 1 | One click opens an exercise for editing | free | [x] |
| 7 | Edit rules while a member is training | 20 | [x] |
| 10 | Admin starts and stops a member's workout | free | [x] |
| 3 | "First Last (username)" in every grid and dropdown, search by any of them | free | [x] |
| 2 | Category colours, categories on the booking calendar | 30 | [x] |
| 5a | Deload week | 40 | [x] |
| 5b | Sound at 1 hour, keep screen on | 20 | [x] |
| 9 | Dialog after Stop: tiredness 1-20, then "any problem?" | 40 | [x] |
| 4 | Admin statistics | 40 | [x] |
| 12 | Email fixes and a review of every app email | free | [x] |
| 13 | Modern train-group dialog on the admin calendar | free | [x] |
| 14 | Category column in the admin train-groups list | free | [x] |
| 24 | The questions after Stop also for an admin who stops a member's workout | free | [x] |
| 15 | Client package security update | free | [x] |
| 16 | Encrypted database backups, copies older than 60 days deleted | free | open a copy left |
| 17 | Database files kept out of Docker builds | free | [x] |
| 18 | Own Google sign-in for the backups | free | [x] |
| 20 | Smaller client image (two-stage Dockerfile) | free | [ ] |
| 21 | Build the API on GitHub too | free | to decide |
| 22 | Shorter publish downtime, test before stopping | free | to decide |
| 23 | Main CSS without the extra theme | free | suggested |
| 19 | Server move to Ubuntu 26.04 LTS (Rebuild, same IP) | free | [ ] last |
| 11 | Installable site + push notifications | 150 | waiting for the owner |

Item 8 was merged into 3. Item 11 is not built unless the owner confirms it. Items 15-23 are upkeep of the server, backups and build (agreed 2026-11-28), not app features; they go in this order. The Rebuild (19) comes last, after every other item (decided 2026-12-02).

## How every item is built

- Migrations are generated with the EF CLI and never edited by hand. Only items 2, 5a and 9 need one, one migration each.
- Testing runs on port 5099 against a new, empty database with made-up rows. Never a copy of `API/sqlite.db`, and never ports 8080 or 5173.
- UI uses PrimeReact components and classes, or inline styles.
- Nothing is committed until you say so. Each item is its own commit.

---

## 6. "Ραντεβού" garbled by browser translation (free)

The word already uses a Greek Ρ (checked byte by byte in `el.json`). The real cause is `<html lang="en">` in `Client/index.html`: Chrome thinks the Greek page is English and "translates" it.

- Set `document.documentElement.lang` from the language the member picked, on load and whenever it changes.
- Fixes every word on the site, not only this one.

**Done.** `Client/src/config/i18n.tsx` sets the page language on every language change; `Client/index.html` now starts as `lang="el"` (Greek is the default). Checked in a browser: first visit `el`, switching to German `de`, reload with English `en`, back to Greek `el`. Also fixed the English menu label "Apointment" → "Appointment" in `en.json` (the translation key stays as it was).

## 1. One click opens an exercise for editing (free)

- Tapping an exercise row in a workout plan opens the form in Edit mode, or View mode if the person can't edit.
- The ⋮ menu stays.
- File: `ExerciseListItemComponent.tsx`.

**Done.** Tapping an exercise opens Edit when the person may edit and the page isn't opened for viewing; otherwise the read-only form. The ⋮ button, the menu and the "Watch video" link stay outside the tap area, so they do only what they did before. Also works with the keyboard (Tab, then Enter). Checked on a test database as a member (edit page: only Weight editable, save reached the server; view page: read-only) and as the admin (edit page: every field; view page: read-only; ⋮ → Delete opened only its confirmation).

## 7. Edit rules while a member is training (20)

Rules are read only at Start, and each recording keeps its own week number, so the lock protected almost nothing.

- Server (`WorkoutPlanRulesController.cs`): remove the `IsRuleLockedAsync` check from update; keep it on delete.
- Client: replace the "locked" state with a note: changes apply from each member's next Start.
- If a week a member is on gets removed, the existing code already sends them back to week 1.

**Done.** Saving a rule is no longer blocked while someone trains; deleting still is, with the message "Ο κανόνας δεν μπορεί να διαγραφεί όσο ένα μέλος προπονείται με αυτόν." The Edit form now shows an info note in place of the lock ("Ένα μέλος προπονείται αυτή τη στιγμή με αυτόν τον κανόνα" and that changes apply from each member's next start), and the grid tag reads "Προπόνηση σε εξέλιξη" instead of "Κλειδωμένος". Checked on a test database with a member training on week 3: the admin changed messages and limits, removed week 3, and saved from the form; delete was refused; the running workout carried on and stopped on week 3; the member's next start went back to week 1; once stopped, the tag and note disappeared and delete worked.

**Also fixed in item 7: "Ημέρες απουσίας πριν ζητηθεί η εβδομάδα" was never saved.** The add form didn't send it and the server ignored it on edit, so every rule used 12 days whatever the trainer typed. Now:

- It saves on Add and on Edit. The server accepts 1-365 and refuses anything else.
- The field is required. A new rule starts at 12; a rule saved before this fix (no number stored) shows 12, which is what it was using anyway. No migration.
- The hint under it reads "Η προεπιλογή είναι 12 ημέρες". Emptying the box turns it red with "Συμπλήρωσε αριθμό ημερών" and switches Save off until a number is back.

Checked on a test database: 20 on create and 30 on edit were stored; 0, -5, 366 and 400 were refused. With the member's last workout 5 days ago, 3 days made the next Start ask for the week and 10 days carried on with the same week. In the browser: Add starts at 12 and saved 15; an older rule opened at 12 and saved 25; View shows the number read-only; Save goes off while the box is empty and comes back after Cancel.

## 10. Admin starts and stops a member's workout (free)

- Server (`WorkoutPlanRecordingService.cs`): `StartAsync` and `StopAsync` currently allow only the plan's owner. Also allow callers with the recordings admin-view permission.
- The recording stays under the member; `CreatedBy_Id` records the admin who started it.
- Client: Start and Stop on the admin's view of a member's plan. The member sees it running on their phone.
- No after-workout dialog (item 9) when an admin presses Stop.

**Done.** Anyone with both "WorkoutPlanRecordings_Add" and "WorkoutPlanRecordingsAdmin_View" can press Start and Τέλος on a member's plan in the admin pages. Without both, the old "Μόνο το μέλος ξεκινά και σταματά το χρονόμετρο" note stays. The admin's Start dialog opens with "Η προπόνηση καταγράφεται για το μέλος: <name>". The recording is filed under the member, with the admin in `CreatedBy_Id`.

Two devices can now act on one plan, the member's phone and the admin's desk, so:

- Start asks the server again first. If the other device already started, the bar switches to the running timer instead of opening the dialog.
- A Start or Stop that fails (for example, the other device already stopped it) shows the server's message and refreshes the bar and the plan.
- Item 9 still has to skip its dialog when the admin presses Stop. Nothing to do here until item 9 is built.

Also in item 10: the Start dialog's data (the start context) is only given to the plan's member or a recordings admin. Before, any logged-in member could read it for any plan number. Someone else's plan now answers "not found". On the admin pages the timer bar is left out for staff without the recordings admin permission, instead of showing them an error.

**Also in item 10: workout plans locked down (security fix).** Found while testing. Any logged-in member could read any plan by its number, including the owner's email, address and medical history, and could rename another member's plan or change its weights. Now:

| Endpoint | Before | Now |
|---|---|---|
| `GET WorkoutPlans/{id}` | anyone logged in | the plan's member or a plans admin; anyone else gets "not found" |
| Plan owner in every plan reply (page and grid) | the member's whole record, medical history included | name, username, photo and status colour only (`WorkoutPlanOwnerDto`) |
| `PUT WorkoutPlans/{id}` (Edit plan) | any member | plans admins only (members never had the button) |
| `PUT Exercises/{id}` | any member, any exercise, every field | the plan's member changes the weight only, as the form already allowed; plans admins change everything |
| `GET Exercises/{id}`, `GET ExerciseHistories/{id}`, `GET WorkoutPlanRecordings/{id}` | anyone logged in | the plan's member or an admin |
| `PUT ExerciseHistories/{id}` | any member could rewrite history | plans admins only (the app never edits history) |
| `POST WorkoutPlanRecordings` (the generic create) | open to members | refused; Start is the only way to create a recording |

Saving a plan no longer writes anything to the member's record. `PUT Exercises` used to save whichever exercise id was in the request body after checking the one in the URL; for members it now saves the checked exercise only.

Checked on a test database with made-up personal data: 37 checks covering every row above (other members refused, own data and admin access still working, the member's record unchanged after an admin save). In the browser: the admin plans list still shows names and status colours; the admin's Edit plan saves; the member changed a weight by tapping the exercise and it stayed after reload; opening another member's plan by URL shows "Δεν βρέθηκαν δεδομένα."

Checked on a test database: the admin started, stopped, and stopped a workout the member started; the member stopped one the admin started; the member saw the admin's workout running. A member, and a trainer without the recordings permissions, were refused on someone else's plan. In the browser, a member page left open showed Start; after the admin started, pressing Start showed the running timer (no dialog); after the admin stopped, pressing Τέλος showed the error and went back to Start, with the plan header updated. The member's own Start and Τέλος work as before, and their dialog has no admin line.

## 3. "First Last (username)" everywhere (free)

Example: `Αλεξ Ψυχογυιος (apsychogyios)`. Username only when both names are empty.

- One shared way to show a member, used by every grid's user column (`chipTemplate` / `memberTemplate`), every user dropdown and autocomplete, and the grid filter dropdown (`DataTableFilterIdComponent.tsx`, which shows only the username today).
- Search: every typed word must match the first name, last name or username, ignoring accents and case (the existing `normalize()` database function). So "Γιάννης Παπ" finds Γιάννης Παπαδόπουλος.
- The Users admin grid keeps its separate first name / last name / username columns.
- Security: limit the Users `Lookup`, `AutoComplete` and `GetDataTable` endpoints to admins. Today any logged-in member can read the whole member list. Check first which member screens call them.

**Done.**

*Display.* One shared piece (`UserChipComponent` with `formatUserName` in `services/UserNameService.tsx`) shows a member as picture or initials plus "First Last (username)". The first letter of each name is raised; a member with no names shows the username, and before this such a row crashed the page. It's used by:

- every member column: workout plans, recordings, subscriptions, subscription requests, attendances, participants (all three grids), train groups (trainer), emails, exercise history
- the member dropdowns
- the grid filter, whose labels now say "Name (username)", so two people with the same name can be told apart
- the email recipients box (name, username, and the email address beside it)
- the subscription-decision dialog, the attendance form and the admin Start dialog

The status colour stays where it was shown before (plans list, participant grids, dropdowns). The Users page keeps its separate columns. Not changed: the member's own name in the top bar and on their profile, and the plan header.

*Search.* Every typed word has to match first name, last name, username, email or phone, with no accents and any case, in any order. "γιαν παπ" finds Γιάννης Παπαδόπουλος only, and a pasted "Name (username)" works. Results are sorted by name. The grid filter used to throw away the server's matches with a second accent-sensitive check in the browser, so searching it by name never worked; fixed.

*Security (the user asked to include the whole Users controller).*

| Endpoint | Before | Now |
|---|---|---|
| `Users/Lookup`, `Users/AutoComplete` | every member, to anyone | everyone for staff holding a picker permission (`Users_View`, `TrainGroups_View`, `TrainGroupParticipants_View`, `WorkoutPlansAdmin_View`, `WorkoutPlanRecordingsAdmin_View`, `SubscriptionsAdmin_View`/`_Edit`, `Mails_View`/`_Add`); anyone else gets only themselves. AutoComplete no longer sends medical history or address |
| `Users/GetDataTable` | anyone | `Users_View` |
| `GET Users/{id}` | anyone, full record | your own, or `Users_View` |
| `PUT Users/{id}` | anyone could edit anyone, role included (a member could make themselves Administrator) | `Users_Edit` edits anyone as before; otherwise your own profile only, taking just first name, last name, address, medical history and photo |
| `DELETE Users/{id}` | anyone could delete anyone | `Users_Delete` |
| Trainer in `Users/TimeSlots` and `TrainGroupDates/TimeSlots` | the trainer's full record to every member | name and photo only (`TrainerDto.From`) |
| `TrainGroups/GetDataTable` (admin train-groups list) | anyone, each row carrying the trainer's full record | `TrainGroups_View` (staff). The trainer goes out as name, username and photo (`TrainerDto.ForStaff`) |
| `PUT TrainGroups/{id}` | the body's trainer object was mapped onto the saved group | the trainer is never written through a group; `trainerId` alone says who it is. The form no longer sends it |

Checked on a test database with made-up members (Γιάννης Παπαδόπουλος, Γιάννης Κωνσταντίνου, Ελένη Παπαδοπούλου, one with no names): 43 API checks covering search and the Users rows above, as member, trainer and admin, plus 26 for the train-groups rows (a member is refused, staff rows hold no email, address or medical history, the trainer filter works, a save carrying a changed trainer leaves the trainer's record untouched, the booking calendar is unchanged). In the browser:

- The plans list shows the new names, with status colour.
- The filter finds "γιαν παπ", filters the list, and restores from the URL.
- The plan dialog's member dropdown finds "ελενη" and "γιαν κων".
- The email box shows name, username and email.
- The member saved their own name and medical history.
- The booking calendar still shows the trainer.
- The admin train-groups list shows the trainer as "Κώστας Γυμναστής (Trainer)", and editing a group from it saves.

## 2. Category colours, categories on the booking calendar (30)

- New `Color` field on `TrainGroupCategory` (migration).
- Category form: at least 6 preset colours that read well in light and dark mode, plus a colour picker for a custom colour.
- Booking calendar: category filter buttons like the admin calendar's tabs, and a coloured category label on each session (mockup B).
- Admin calendar: sessions use their category colour.
- Day buttons keep their dots without colour; the dots already mean "you're booked that day".
- Sessions without a category: grey, with their own filter.

**Done.** One migration, generated with the EF CLI: `Migration_22` adds `Color` (text, up to 7 characters, empty by default) to `TrainGroupCategories`. Existing categories keep an empty colour and show a preset picked by their id until someone opens and saves them; saving stores the colour they were showing.

*Colours.* Eight presets (teal, blue, purple, pink, red, orange, amber, green) plus grey for "no category". The app runs on whichever of its ~30 PrimeReact themes the user picked, so each preset was measured: at least 3:1 contrast against every theme's card colour, white through the darkest. Labels never put text on the full colour: they use a light tint of it under the theme's own text colour, so any custom colour stays readable on any theme. Shared code: `Client/src/services/CategoryColorService.tsx` and `Client/src/components/core/category/CategoryTagComponent.tsx`.

*Category form.* The eight presets as round swatches, then a rainbow swatch that opens a colour picker for any other colour, the hex code, and a preview of the label as it shows on the calendar. A new category starts on the first preset no other category uses. The categories list has a colour column. The server accepts only `#rrggbb` (or empty), stores it in lower case, and members still cannot add or change categories.

*Booking page (mockup B).* Under the day's heading, a row of filter buttons: "Όλα", one per category with its colour dot, and "Χωρίς κατηγορία" on days that have such sessions (it stays while selected, so it doesn't vanish when the member changes day). Each shows its count, and the row scrolls sideways on a phone. Each session has a 4px bar in its colour down the left edge (grey for none) and a tinted category label beside the title. The day buttons keep their uncoloured dots. A gym with no categories sees the page as before.

*Admin calendar.* Each category tab has its colour dot, a "Χωρίς κατηγορία" tab is added on the same rule, and each session button is tinted in its colour with the bar on the left. The category dropdown in the train-group form shows the dots too.

*Bug fixed along the way.* Opening a train group's edit page by its link (or refreshing it) didn't load the group's category, and saving any field then removed the group from its category. `TrainGroupAdminFormPage` now loads it. Confirmed before and after on the test database.

Checked on a test database with made-up categories and sessions: 31 API checks (migration on a fresh database, valid and invalid colours on add and edit, lower-casing, member refused, every role reads the colours from the lookup, other lookups unchanged, each session carries its category). In the browser: the categories list and form (free preset preselected, custom colour, an old category saving its preset), the admin calendar tabs and buttons, the booking page filter and colours on a dark and a light theme, and at phone width with no sideways scroll.

Noticed, not changed: `API/JsonConverter/JsonDateTimeConverter.cs` turns stored times into UTC using the server's own time zone. On a computer set to Greek time (like the test PC) every time comes out 2 hours early and each save of a train group moves it 2 hours earlier. A server running on UTC is not affected.

## 5a. Deload week (40)

- New `IsDeload` checkbox on each rule week (`WorkoutPlanRuleWeek`, migration), in the rule form next to the week's message.
- The trainer's week message becomes the deload instruction ("Μείωσε τα κιλά 40%, ίδιες επαναλήψεις"). If there's none, a default line is shown.

What the member sees (no extra dialog to dismiss):

1. **Start dialog.** When the week about to start is a deload week, the dialog opens with a deload panel on top: "Εβδομάδα αποφόρτισης", the week number and the trainer's message. The button reads "Έναρξη deload προπόνησης". This is the moment that matters, before they pick their weights.
2. **On Start.** A short falling two-note sound plays (different from the 1-hour sound), and the deload banner slides in at the top of the plan.
3. **During the workout.** The banner stays pinned at the top while they scroll through exercises, and the timer bar at the bottom shows a "Deload" tag next to "In progress".
4. **Plan list.** A "Deload" badge on the plan while its current week is a deload week.

Colour: a calm teal, not amber or red, so it reads as "lighter week" and not as a warning.

The sound code is written here and reused by 5b.

**Done.** One migration, generated with the EF CLI: `Migration_23` adds `IsDeload` (true/false, false by default) to `WorkoutPlanRuleWeeks`, so every existing week stays a normal week.

*Rule form.* Each week has an "Εβδομάδα αποφόρτισης" checkbox beside its message. When the trainer writes nothing for a deload week, the member sees a default line: "Αυτή την εβδομάδα προπονήσου πιο ελαφριά, με λιγότερα κιλά και σωστή τεχνική". The empty message box first showed that line as a hint; the hint was removed on 2026-12-03, so the box stays blank.

*Start dialog.* The panel shows whenever the week the main button starts is a deload week, in every case: a plan's first workout, "same week or next" (staying on a deload week), a finished week whose next week is a deload week, and "away too long", where it follows the week the member picks. In "same week or next", the "Προχώρα στην Εβδομάδα N" button starts at once with no panel to read, so it carries a "Deload" tag when week N is a deload week (an addition to the plan above).

*On Start.* Two falling notes, made in the browser with no sound file. They play only once the server has confirmed the start, so a failed start stays silent. The banner slides down into place, or simply appears if the phone asks for less motion. The sound code is `Client/src/services/SoundService.tsx`, ready for 5b.

*During the workout.* The banner is pinned at the top with a solid background, so exercises scroll under it, and shows at most two lines of the trainer's message (the full text is in the week's message box). For a week with no message it shows only its title and the week number; the default line appears only in the Start dialog (changed on 2026-12-03). It comes from the server, so it is still there after a reload. The timer bar shows "Deload" next to "Σε εξέλιξη"; in a narrow column the tag moves under the label instead of squeezing it. Both go away on Finish.

*Plan list.* A "Deload" tag next to the week while the plan's current week is a deload week.

*Colour.* The teal of the category colours (`#0d9488`), which keeps 3:1 contrast on every theme's card. Like the category labels, text stays in the theme's own colour on a light tint. Four new texts, in all 21 languages. 16 new tests (4,107 in all), each seen failing with its part of the change switched off.

Checked on a test database with made-up plans: ticking and unticking a week, saving and reopening; six plans covering every Start dialog case above (the right panel, the deload label and the tag where they belong, and none on normal weeks); a deload workout started (both notes in order, the banner and tag in place, still there after a reload, pinned while scrolling, gone after Finish); the plan list tags; a dark and a light theme; phone width.

## 5b. Sound at 1 hour, keep screen on (20)

- On the running workout (`WorkoutPlanRecordingActionsComponent.tsx`): a "keep screen on" toggle (Screen Wake Lock), remembered per phone.
- At 60 minutes from the recording's start (server time): a sound and a message.
- If the page was hidden at 60 minutes, the alert plays when the member comes back while the workout is still running.
- Limitation agreed with the owner: it works only while the workout page is open on screen.

**Done.** No server change and no migration: the server already sends the timer's reading.

*Keep screen on.* A «Κράτα την οθόνη ανοιχτή» switch (first called «Οθόνη πάντα ανοιχτή», renamed on 2026-12-03) on its own row in the timer bar, under the timer and Finish. It is off until the member turns it on, and each phone remembers it for every workout after that. While a workout runs and the page is on screen, the screen stays on. The phone lets go whenever the page is hidden, so it is asked again on coming back and on the next tap. If the phone says no (Android does in battery saver), a short line under the switch says so. A browser that can't do it doesn't show the switch. It needs https, which the live site has.

*1-hour alert.* When the timer reaches 1:00:00, three rising notes play twice, and a «1 ώρα προπόνησης» message with a close button appears at the top of the timer bar. The notes differ from the falling deload notes and are louder, to carry across the gym. It comes once per workout on each device. The message stays until it is closed, even after a reload, and goes away on Finish.

- **Page hidden at the hour** (screen off, another app): the alert comes when the member returns, once the server confirms the workout is still running. A workout that lapsed in the meantime (left running overnight) gives no alert.
- **Sound needs a tap first.** Start counts, and so does any tap during the workout, which covers a page reloaded since Start. If the phone still holds sound back, the notes play at the next tap within 30 seconds. After that, only the message shows.
- **Admin page:** the same switch and alert when the admin runs a member's workout.

Three new texts, in all 21 languages. No new tests: the change is all in the client, which has no test suite, so the count stays at 4,118.

Checked on a test database with made-up plans:
- The switch: on, off, remembered after a reload, asked again after the page was hidden, let go on Finish and on leaving the page, and the warning when refused.
- The alert at 1:00:00: all six notes in order, the message, once only, kept after a reload until closed, and not shown again after closing.
- Hidden through the hour, then back: the alert after the server's answer. A lapsed workout: no alert.
- Held-back sound: played on a tap within 30 seconds, dropped after.
- The deload sound still plays. The admin page. Dark and light themes. Phone width.

The test browser refuses to keep a screen on at all, so the granted case was checked with a stand-in that behaves like a phone. One look on a real phone after publishing is still worth it.

Noted, not changed: on the admin page at 1024 px wide with the side menu open, the plan column is too narrow for the timer bar (the timer and Finish already overlapped there before this item). At 1440 px it fits.

## 9. Dialog after Stop (20 + 20)

Order from the owner: tiredness first, then "how did it go, any problem?".

- **Stop first.** The workout stops the moment they press Stop, as today. The dialog then saves to the stopped recording. Closing it or pressing "Παράλειψη" leaves the answers empty. Workouts that lapse after 3 hours have no answers.
- **Tiredness 1-20.** Twenty number buttons in five labelled rows of four: Πολύ ελαφριά, Ελαφριά, Μέτρια, Δύσκολη, Εξαντλητική, tinted green, then amber, then red. Required to save.
- **Problem.** Two cards: "Όλα καλά" and "Είχα πρόβλημα". The second opens a fixed label "25/11/2026 · nov26 day2" and a required text box. The save button becomes "Αποθήκευση και άνοιγμα ιστορικού".
- **Database (one migration).** On `WorkoutPlanRecording`, a nullable int for tiredness and a nullable bool for "had a problem". Both show in the recordings grid, and the grid can filter on "had a problem".
- **One new endpoint**, for example `POST WorkoutPlanRecordings/Feedback/{id}` with the tiredness and the optional text:
  - The caller must own the recording.
  - It saves the tiredness and the problem flag.
  - With text, it appends to the member's medical history (the editor's HTML): a bold "date · plan title" line, then the member's text, HTML-escaped.
  - The server builds the date and plan title from the recording (Greek time, not UTC, and the recording's stored plan title), so the client can't fake them.
- **After saving with a problem:**
  - Refresh the profile's copy of the user, or the tab shows the old text and a later Save there would erase the new entry.
  - Open the profile on the Medical History tab. `UserProfilePage.tsx` can't select a tab from the URL yet, so add that (for example `?tab=medical-history`).

**Done.** One migration, generated with the EF CLI: `Migration_24` adds `Tiredness` (a number) and `HadProblem` (yes/no) to `WorkoutPlanRecordings`, both empty by default, so every earlier workout has no answers.

*Who is asked.* The member, right after pressing Stop on their own workout. An admin who stops a member's workout is not asked; an admin's own workout asks as usual. A workout that lapses after 3 hours is never asked. (Item 24 later gave the admin the dialog too.)

*The dialog.* As in the mockup: "Η προπόνηση ολοκληρώθηκε", with the plan and the time as the timer shows it ("nov26 day2 · 52:10" rather than "52 λεπτά"). The twenty numbers stay neutral until one is picked. The picked one turns green (1-8), amber (9-12) or red (13-20), and the line beside the question reads "14 · Δύσκολη". Both questions are required: Save with one unanswered shows what is missing under it. "Είχα πρόβλημα" opens the day and plan label, a box for up to 2,000 characters, and "Μπαίνει στο τέλος του ιατρικού σου ιστορικού". "Παράλειψη" or the X closes it with nothing saved; the workout is already stopped.

*Saving.* "Όλα καλά" saves, closes and stays on the plan. With a problem the button reads "Αποθήκευση και άνοιγμα ιστορικού": it saves, then opens the profile on the Medical History tab, read afresh from the server, and scrolls to the end, where the new entry is. A failed save keeps the dialog open, to try again or skip.

*Server.* One new address, `POST WorkoutPlanRecordings/Feedback/{id}`, for the workout's own member once the workout is stopped. Tiredness must be 1-20. The answers are saved once; a second try is refused with "Οι απαντήσεις για αυτή την προπόνηση έχουν ήδη αποθηκευτεί."

*Medical history entry.* A bold "03/12/2026 · nov26 day2" line, then each line of the member's text as a line of its own. The day is the gym's (Greek time) on the day the workout started, and the title is the one stored with the workout, so the phone cannot change either. The text appears exactly as typed and cannot add formatting. An empty history starts with the entry.

*Recordings grid.* Two new columns, in the member's recordings and on the admin page: "Κούραση" (the number and its band, in its colour) and "Πρόβλημα" ("Ναι" with a warning tag, "Όχι", or "—" when there are no answers). Both sort. "Πρόβλημα" has a Ναι/Όχι filter, which is kept in the address like the other filters.

*Profile.* A link can open any tab with `?tab=`: `details`, `phone-numbers`, `subscriptions`, `medical-history`, `health-questions`, `attendances`, `next-trainings`. Choosing a tab does not change the address.

19 new texts on screen and one new server message, in all 21 language files (Greek and English; the others show English for now, like the other workout texts). 45 new tests (4,163 in all). Each part of the server change was switched off in turn (22 changes), and a test caught every one.

Checked on a test database with made-up plans:
- Save with nothing picked, then with an empty problem box: the right messages, gone once answered.
- 1, 10, 14 and 20: the right colour and line.
- A problem of two lines with `<b>` and `&` in it: saved, and the profile opened on the history, scrolled to the new entry after the earlier text, shown as typed.
- "Όλα καλά": closed and stayed. "Παράλειψη" and the X after picking a number: nothing saved.
- The new columns, both filter values, sorting by tiredness, the filter after a reload.
- An admin stopping a member's workout: no dialog. The admin's own workout: the dialog.
- Phone width, a dark and a light theme.

Noted, not changed: the two columns make the recordings grid wider. On the admin page with the side menu open it now scrolls sideways even at 1920 px (it already did below about 1,700 px), and the member's recordings window scrolls below about 1,550 px. On phones it already scrolled.

## 4. Admin statistics (40)

On the existing admin charts page (`pages/administrator/ChartsComponent.tsx`):

- Subscriptions over time with a week / month / year switch. Number of subscriptions, no money.
- Busiest days and hours: a weekday × hour grid counting attendances.
- Top train groups by attendance.
- The last two share a 30 / 90 / 365-day selector, starting at 90 days.

**Done.** No migration. The server side is in `API/Controllers/ChartsController.cs` with the new `Core/Dtos/Chart/AttendanceChartsDto.cs`, and the page in `Client/src/pages/administrator/`: `ChartsComponent.tsx` and the new `AttendanceChartsComponent.tsx`.

*Who sees what.* The subscription panels are unchanged: they need "SubscriptionsAdmin_View". The new attendance card needs "TrainGroups_View", the permission the attendances list itself asks for. So administrators and trainers see it (trainers already reach this page from the Admin menu), and nobody sees counts the list would hide from them.

*Subscriptions over time.* «Εβδομάδα / Μήνας / Έτος» beside the title, starting on «Μήνας» as before. It counts the lessons approved, like the old monthly chart, and no money:
- 12 weeks, Monday to Sunday, each labelled by its Monday («2/11»), with the whole week in the tooltip («2/11 – 8/11»);
- 12 months;
- every year from the first one with an approval, the last 10 at most.

Each ends with the current week, month or year, and one with nothing approved shows as an empty place rather than being skipped. Fixed on the way: approvals are now counted on the gym's calendar. Before, one approved just after midnight Greek time on the 1st counted in the month before.

*Busiest days and hours.* A timetable with the days across, Monday first, and the times sessions start at down the side. Only times that had anybody get a row. Each cell shows its count, shaded as strongly as it is busy, and names its day and time on hover; each time and each day has its total.
- The time is the one the session had on the day, copied down with the attendance, so a group moved from 18:00 to 19:15 keeps its earlier sessions at 18:00.
- The day is the gym's day.
- A session written in by hand with no time counts in the card's total but has no cell. That is why the grid has no total of totals: it would differ from the card's.

*Top train groups.* The ten with the most attendances in the period, each with its category colour, time, trainer, a bar and its count. A group that still exists shows its name, time and trainer as they are now, and counts all its sessions, also those from before a rename or a move. A deleted group, or a session written in by hand, shows the name, time and trainer copied down on the day, with «Διαγραμμένη» as on the attendances page. Equal counts go by name, then time.

*The period.* «30 ημέρες / 90 ημέρες / 365 ημέρες» beside the card's title, starting on 90, with «1.201 παρουσίες» under it. Each counts back from today, today included. The server sends all three at once, so switching is instant.

*Narrow screens.* The week and the list sit side by side from 1,200 px; below that the list goes under the week, because next to the admin menu a laptop is too narrow for both. On a phone the week scrolls sideways while the times stay in place, and the names in the list wrap instead of being cut off.

Counts are written as the app's language writes them (1.201 in Greek). 10 new texts in all 21 language files (Greek and English; the others show English for now); «Εβδομάδα» was already there. 40 more tests (4,298 in all): 16 for the charts, and 24 from the four checks every Core class gets, for the six new ones. The approved list of answers (`Contracts/Answers`) has the new fields. Each part of the server change was switched off in turn (33 changes), and a test caught 30 of them, one only after a test was added for it (a grant dated after this year). The other three cannot change what a test sees:
- two read the stored clock without its step to UTC, which makes no difference in the tests or on the server, both on UTC. The browser check, on a computer on Greek time, covered them: the grid's times matched the calendar's.
- one loads a day more than the longest period, which every period then leaves out.

Checked on a test database with made-up members, ten groups and a year of attendances and approvals: one group stopped 40 days ago, one started 50 days ago, an old group was deleted 100 days ago, and one session was written in by hand with no time.
- Every total, grid cell and top list, and every weekly, monthly and yearly sum, matched a count made separately from the database.
- 30, 90 and 365 days; «Εβδομάδα», «Μήνας» and «Έτος», and the week tooltip.
- The stopped group missing from the last 30 days; the deleted group and the hand-written session with their tag.
- 1,024 px with the menu open, phone width, a dark and a light theme.

The check found and fixed:
- The server leaves out empty fields, and the page looked for them the wrong way: a deleted group would have shown no tag, a session with no time would have broken the list, and a group with no category would have taken a wrong colour.
- The grid's total of totals (1.200) disagreed with the card's (1.201) because of the hand-written session; it is gone.
- Counts had no thousands separator.
- At 1,024 px with the menu open, Sunday and the totals were cut off at the side. On a phone the times scrolled away with the days, and the names in the list were cut to two or three letters.

Noted, not changed (each could be a new item):
- A session written in by hand shows «Διαγραμμένη» in the list, as on the attendances page: neither can tell it from a deleted group.
- On a phone the admin menu keeps a column of icons, which leaves every admin page about 220 px wide. The week needs about 380, so it scrolls.
- The admin home page scrolls sideways by about 9 px at every width: the page's outer grid is wider than its frame. It did so before this item.

## 12. Email fixes and a review of every app email (free)

**The bug the owner found.** The "one subscription left" email (`TrainGroupΑttendancesController.cs`, `GetAttendanceEmailBody`) has the title "only one subscription left" and "Remaining: 1", then ends with "This was your last remaining subscription". The last line contradicts the rest. It should say that one is left, and how to renew before it runs out.

**Emails the app sends:**

| Email | Where | Problems found so far |
|---|---|---|
| One subscription left | `TrainGroupΑttendancesController.cs` | The contradiction above |
| Subscription request answered / renewed | `SubscriptionsController.cs` | Review the wording |
| Bookings added / removed | `GmailEmailService.SendBookingEmailAsync` | Shows a "No bookings were added" section even when only removals happened, which reads like a system log |
| Password reset | `AuthController.cs` | Hard-coded English, not translated |
| Owner's own emails | `MailsController.cs` | Written by the owner; only the shared layout below applies |

**What the review covers:**

- Every email is checked for logic: numbers, dates and wording agree with each other and with what actually happened.
- Professional tone for a gym, in correct Greek and in the other languages the app ships.
- One shared layout for all of them: the gym's name at the top, a short greeting, the message, a button linking to the right page (profile, bookings), and a sign-off with the gym's name.
- The greeting doesn't use the member's name. Greek names change form when you address someone (Αλέξης → Αλέξη), and getting that wrong looks careless.
- Train group titles and names are HTML-escaped in emails.
- Sections that have nothing in them are left out.

**Language: always Greek (decided).** Today emails are written in the language of whoever triggered them (the trainer's or admin's browser language, sent with each request). Every app email will be built in Greek regardless of that, so no migration. The email texts still live in the translation files; only the Greek ones are used for email.

**Done.** No migration. The words of every email are now in one place, `Business/Services/Email/EmailWriter.cs`, and its look in one layout, `EmailLayout.cs`. The controllers and the booking email only say which email to send.

*Always Greek.* Every email is written in Greek, whoever sent it and whatever language their screen was in. The answer on the sender's own screen stays in their language. The texts are still in the translation files, so the wording can be corrected without a code change.

*The layout.* Every email has the same parts:
- the gym's name at the top (the Gmail sender name),
- a white card with a heading and «Γεια σου,» with no member name,
- numbers as label and value rows, and the trainer's comment in a box of its own,
- one button to the right page,
- «Φιλικά,» and the gym's name.

It is built with tables and inline styles, so Gmail, Apple Mail and Outlook show it the same way, and it narrows on phones. Everything put in is HTML-escaped: group titles, comments, subjects. The informal «εσύ» is used throughout, as in the rest of the app.

*One subscription left (the owner's bug).* The heading «Σου απομένει μία συνδρομή», then the session, the date in Greek («Τετάρτη 5 Μαρτίου 2031» instead of 05/03/2031), «Υπόλοιπο συνδρομών 1», and how to renew before the last one: talk to the trainer or send a request from the profile. The «Αίτημα για συνδρομές» button opens the profile on the Subscriptions tab. The closing line "This was your last remaining subscription" is gone. A session written in by hand has no group, so its row is left out rather than left empty.

*Subscriptions.* Five emails, each with its own heading:
- renewed: added, and the balance;
- request approved: asked for, added (the two can differ), and the balance;
- request not approved: asked for, the balance, and what to do next;
- request cancelled;
- a correction: removed, and the balance.

One logic fix: deleting a request that was still waiting used to send "a correction to your subscriptions", although nothing the member held had changed. It now says the request was cancelled. What is owed still reads as «Συνδρομές που λείπουν», never as a minus. The button is «Δες τις συνδρομές σου».

*Bookings.*
- Only what changed is listed, and a section with nothing in it is left out. The sections, in this order:
  - «Νέα κράτηση» / «Νέες κρατήσεις»;
  - «Κράτηση που σταματά» / «Κρατήσεις που σταματούν»: a booking stopped from a later date, with from when and that the sessions before it stay booked;
  - «Ακυρωμένη κράτηση» / «Ακυρωμένες κρατήσεις».
- Every booking names its group, its day in Greek and its hours, for example «Κάθε Τετάρτη · 18:00–19:00 · από τις 9 Δεκεμβρίου 2026» or «Παρασκευή 7 Μαρτίου 2031 · 07:30–08:15». The old email listed bare dates and English weekday names.
- Under a new recurring booking:
  - the dates it has no place on because the group was full, and how to rejoin;
  - the one-offs it took in («Η μεμονωμένη κράτησή σου στις … περιλαμβάνεται πλέον σε αυτήν»). These used to be listed as cancelled.
- The subject:
  - «Επιβεβαίωση κράτησης» when anything was booked;
  - otherwise «Ακύρωση κράτησης» when anything was cancelled;
  - otherwise «Αλλαγή κράτησης»: only a booking stopped from a later date, which is not a cancellation, because its earlier sessions stay.
- A change that changes nothing sends no email. It used to send "No bookings were added / No bookings were removed".
- The calendar files are explained only for the kinds that are attached, and each line says what its files do: the «add» files add the session or update it (a stopped booking comes back with its end), and the «cancel» files take off what no longer applies (also the old entry of a one-off a new booking took in).
- The «Οι κρατήσεις μου» button opens the booking page on the member's own list. This is new: the booking page reads `?tab=my-bookings`.

*Password reset.* In Greek; it was hard-coded English. It has:
- what was asked for;
- an «Ορισμός νέου κωδικού» button;
- that the link works for 24 hours;
- the address written out, for mail programs that hide buttons;
- "if you did not ask for this, ignore it".

The copy kept on the Emails page still has no link.

*The owner's own emails.* The gym's name on top and the same card. The text is left exactly as written, with no greeting or sign-off added, because the owner writes their own.

Translation files: 15 old texts removed, 7 reworded and 37 new, in all 21 files. Greek and English have real text; the other languages show English, as they do for the other newer texts. 4,258 tests in all (4,163 before). Each part of the change was switched off in turn (37 changes, then 24 more for the booking email after the browser check), and a test caught every one.

*Checked in a browser* on a test copy with an empty database and made-up members and groups. Every kind of email was produced through the app (14 emails), each sent from a screen set to German:
- all 14 came out in Greek;
- the numbers, dates and hours agree with what was done and with the booking page;
- the «Οι κρατήσεις μου» button's address opens the booking page on the member's own list.

The check found three faults in the booking email, fixed before finishing:
- a booking stopped from a later date was titled «Ακυρωμένη κράτηση», under the subject «Ακύρωση κράτησης», although its earlier sessions stay;
- the line for the «cancel» files spoke of cancelled sessions, also when the file only removes the old entry of a one-off a new booking took in;
- the line for the «add» files did not say that a file can also update a session already in the calendar.

Noted, not changed (each could be a new item):
- The plain-text part of every email is still its HTML, so a mail program that shows only text shows the tags.
- The cancellation entry in the calendar file is still titled "Cancelled: …" in English.
- Deleting a subscription with the grid's plain Delete sends no email; only "Remove" with "notify" does.
- The grant form allows 1 and up, but a hand-made request with a negative amount is accepted and would send "renewed".
- A link from an email opens the sign-in page when signed out, and after signing in the app does not return to the page the link was for.

## 13. Modern train-group dialog on the admin calendar (free)

Clicking a session on the admin calendar (`TrainGroupAdminCalendarPage.tsx`) opens a dialog. Today it has:

- No title, so nothing says which group or which day it is.
- A fixed width of 70% of the screen (`GenericDialogComponent`), cramped on a phone.
- A row of plain buttons: "Take attendances", and "Disable for this day" (or "Enable for this day").
- The group's details as a greyed-out form of seven fields (title, start, duration, places, trainer, category, description).
- The participants grid underneath, with technical columns such as "Visible in profile after".

Proposed (a mockup goes to you first, as with item 2):

- A header that says what this is: the group's title, the day and time ("Τρίτη 24 Νοεμβρίου · 18:00–19:00"), its category label in colour, the trainer, and booked places out of the maximum. A clear "Cancelled for this day" label when it's disabled.
- The day's participants as the main content: each member with picture and name, recurring or one-off, lessons left, and whether attendance is taken.
- "Take attendances" as the main action. "Disable for this day" moves aside as a quieter red action and still asks to confirm; "Enable for this day" takes its place when the day is disabled.
- The details as a short summary instead of the greyed-out form, with an "Edit group" button that opens the group's edit page.
- Full screen on a phone.

**Done.** No migration and no server change. The new dialog is `Client/src/pages/train-group-admin/TrainGroupSessionDialogComponent.tsx`, built as in the approved mockup, with every member in one list and no pages.

*Header.* The category label in its colour, the places as «6 / 8 θέσεις» (amber, with «Πλήρες», when full) and, on a disabled day, «Ακυρωμένη για αυτή την ημέρα» in red. Then the title, the day and hours («Τρίτη 8 Δεκεμβρίου · 18:00–19:00», only the start for a group with no duration) and the trainer. On a computer the dialog is 45rem wide.

*Actions.*
- «Πάρε παρουσίες» comes first.
- «Επεξεργασία ομάδας» opens the group's edit page.
- «Απενεργοποίηση για αυτήν την ημέρα» is a quieter red button and asks first. The question names the session and the day, and says that it will not show on the booking page, that the bookings stay, and that no email is sent, so the members should be told.
- «Ενεργοποίηση για αυτήν την ημέρα» (green) replaces it on a disabled day and needs no question.
- As before, only those allowed to edit groups see the edit, disable and enable buttons.
- After disabling or enabling, the dialog stays open on the same day and shows the new state. It used to close and send the calendar back to today.

*Participants.* Everyone who holds a place that day, in one list without pages, by name:
- picture (or initials) and name;
- «Επαναλαμβανόμενη» or «Μεμονωμένη» (every place on a fixed-day group counts as single);
- «Υπόλοιπο» in the balance's colour;
- «Παρών» or «Χωρίς καταγραφή».

Above the list are the number booked and «Παρόντες: n». A day with nobody says «Κανείς δεν έχει κράτηση αυτή την ημέρα». The list is read again when the attendances window closes.

*Details.* The greyed-out form is gone. Start, duration, places, trainer and category are in the header. The description, when there is one, sits in a box under the list, with its line breaks kept.

*Phone.* Full screen, with the list scrolling and the buttons at the bottom. The two smaller buttons share a row when their labels fit and take a row each when they don't (at the default text size they take a row each).

*Fixed on the way.*
- «Πάρε παρουσίες» offered only the ten members on the old grid's current page. It now offers everyone booked that day.
- Ticks left in one session's attendances window could be saved for the next session opened, because they were cleared only after a successful save. They are now cleared whenever a session is opened.

`TrainGroupParticipantGridComponent.tsx`, the old grid used only here, is deleted. The page no longer reads the group itself: the day's sessions already carry what the header needs.

14 new texts, in all 21 language files (Greek and English; the others show English for now, like the other newer texts). No tests were added: the change is client-only, and the client has no test setup. The two changed files pass a strict TypeScript check, and the client builds.

*Checked in a browser* on a test database with made-up members and groups:
- a group with a category, recurring and single bookings, balances above, at and below zero, two attendances taken and a two-line description;
- a group with 12 members: all listed, and all 12 offered for attendances;
- attendances taken from the dialog: the list updated (Παρόντες 2 → 4, the two balances one lower);
- a full group disabled through the question and enabled again, staying open on its day; «Όχι» changed nothing;
- a fixed-day group, and a group nobody booked;
- «Επεξεργασία ομάδας» opens the group's edit page;
- a tick left in one session's attendances is gone in the next;
- phone width, a resize across it with the dialog open, a dark and a light theme.

The check found three faults, fixed before finishing:
- The grey labels (the places, «Χωρίς καταγραφή») came out in the loud primary colour, because none of the themes colours a "secondary" label. They are now drawn with PrimeFlex's surface classes.
- On a phone, «Απενεργοποίηση» was cut off at the default text size.
- The dialog kept the size it first opened with: a window resized (or a tablet turned) across the phone width kept the old one.

Noted, not changed (each could be a new item):
- The day's session list beside the calendar does not mark a disabled session.
- The app's other "secondary" labels (on the booking page, the workout plans, the health questions, the exercise history and the phone numbers) still come out in the primary colour.
- On a computer that is not set to UTC, the API shows every session's hours shifted by the computer's offset, and an end time can come before the start. The booking page shows the same. The live server runs on UTC and is not affected.

## 14. Category column in the admin train-groups list (free)

The list at Admin → Train Groups (`TrainGroupAdminPage.tsx`) doesn't show categories.

- A new "Category" column with the category's coloured label, the same one as on the calendars. Empty for groups in no category.
- Filter by one or more categories, like the trainer filter, with the colour dots, plus "Χωρίς κατηγορία".
- Sort by category name. The column holds the category's id, so the server sorts by the name itself (`TrainGroupsController.cs`).
- No migration.

**Done.** No migration.

*Column.* "Κατηγορία" comes right after the title, with the same tinted label as the booking calendar. It is empty for groups in no category. Names and colours come from the category list the page loads once, as on the admin calendar.

*Filter.* A multi-select with each category's colour dot, in name order, and "Χωρίς κατηγορία" (grey) last. Pick any number. The choice is kept in the link like the other filters and comes back after a reload. It is narrower than the trainer filter (10rem instead of 14rem), since category names are short. New `Client/src/components/core/datatable/DataTableFilterCategoryComponent.tsx`.

*Sort.* By the category's name, A→Z or Z→A. Groups in no category come last either way, and groups in the same category go by title. The server does it in `TrainGroupsController.cs`, and the filter too, because the generic filter couldn't pick out the groups in no category. Two small helpers are added to the repository (`ThenBy` and `ThenByDescending` by key). 11 new tests (4,118 in all), each seen failing with its part of the change switched off.

Checked on a test database with made-up categories (one with no colour, which shows its preset) and groups, created out of name order: the labels, the filter with one category, several, and "Χωρίς κατηγορία" (rows and count right), the filter kept after a reload, both sort directions, a dark and a light theme, phone width (the page doesn't scroll sideways, the grid scrolls in its own box as before). The new column makes the grid wider: with the side menu open, it now scrolls sideways at 1440px and fits at 1920px.

## 24. The questions after Stop also for an admin who stops a member's workout (free)

Added by you on 2026-12-04. Item 9 left the admin out on purpose: an admin who pressed Τέλος on a member's workout got no dialog, and the server refused an admin's answers. Now the admin sees the same dialog and can answer for the member or skip it.

**Done.** No migration.

*Who is asked.* Whoever pressed Τέλος: the member on their own workout as before, or staff on a member's workout in the admin pages. That takes "WorkoutPlanRecordings_Add" and "WorkoutPlanRecordingsAdmin_View", the same as Start and Τέλος there. A workout that lapses after 3 hours is still never asked. The answers are still saved only once, whoever gives them.

*The dialog.* The same dialog, with one line at the top, as in the admin's Start dialog: «Απαντάς για λογαριασμό του μέλους: <name>». The questions still speak to the member, so the admin can ask them as written. Under the problem box the line reads «Μπαίνει στο τέλος του ιατρικού ιστορικού του μέλους». The member's own dialog, and an admin's own workout, are unchanged.

*Saving.* The answers are the member's: the tiredness and the problem flag go on the member's workout, and the problem at the end of the member's medical history, never the admin's. The entry looks the same as one the member wrote. With a problem, «Αποθήκευση και άνοιγμα ιστορικού» opens the member's profile in the admin pages on the Medical History tab, scrolled to the new entry. Staff who can't open member profiles (no "Users_View") get a plain «Αποθήκευση» that stays on the plan. «Όλα καλά» and «Παράλειψη» stay on the plan, as for the member.

*Server.* `POST WorkoutPlanRecordings/Feedback/{id}` also takes the answers from a recordings admin, through the same check as Start and Τέλος (`WorkoutPlanRecordingService.cs`, `WorkoutPlanRecordingsController.cs`). Anyone else still gets "not authorized".

The client side is in `WorkoutPlanFeedbackDialogComponent.tsx` and `WorkoutPlanRecordingActionsComponent.tsx`. 2 new texts in all 21 language files. 4 more tests (4,302 in all): the old "only the member answers" tests now check that an admin's answers go to the member's history, and that another member, or staff without the Add permission, are still refused. Each part of the server change was switched off in turn (6 changes), and a test caught every one.

Checked on a test database with a made-up member (with a medical history), an admin, and a coach role with every admin permission except "Users_View":
- The admin stopped the member's workout: the dialog with her name. 14 and a problem: saved, and her profile opened in the admin pages with the entry at the end, after her earlier text.
- The admin: «Όλα καλά» saved and stayed on the plan. «Παράλειψη» after picking a number saved nothing.
- The coach: the same dialog, with «Αποθήκευση» instead of opening the history. The entry went to her history.
- The member's own Stop: no admin line, «Μπαίνει στο τέλος του ιατρικού σου ιστορικού», and her own profile opened with the new entry after the two the staff wrote.
- The admin's own workout from the admin pages: no member line, as before.
- Phone width: the name line wraps to three lines and the questions scroll under it, as in the admin's Start dialog.

## 15. Client package security update (free)

**Done.** `npm audit fix`, without `--force`, in `Client`: 101 packages updated only within the versions `package.json` already allows (React Router 6.30.1 → 6.30.6, i18next 25.5.3 → 25.10.10, i18next-http-backend 3.0.2 → 3.0.6, lodash-es 4.17.21 → 4.18.1, Vite 7.1.7 → 7.3.8 and their helpers). Only `package-lock.json` changed. All high-severity warnings are gone. The 5 left need major upgrades (React Router 7, i18next 27) or have no fixed version yet; left for later.

- On your PC: run `npm install` in `Client` once, while `npm run dev` is stopped.
- Checked with the built client against a test API on a new database: login, admin calendar, users and categories lists, moving between pages, the email editor (bold text), the profile's Medical History tab, a theme change, and Greek → English.

Noticed, not changed: the rich-text editor's setup lists a "bullet" format that Quill 2 doesn't have, so the browser console shows a warning. Bullet lists still work. It was there before the update.

## 16. Encrypted database backups, copies older than 60 days deleted (free)

**Code done** in `.github/workflows/dbBackup.yml` and `PublishNewApp.yml`:

- Each copy is a password-protected zip (AES-256, made with 7-Zip on the server); the password is the `GDRIVE_BACKUP_PASSWORD` secret. The zip is `sqlite_<date>_<time>.zip` with `sqlite_<date>_<time>.db` inside, in the Drive folder `DB_Backups/Damianakos-encrypted`. Each copy is uploaded once under its own dated name: nothing is renamed or overwritten, and the newest copy is the one with the latest date.
- Changed on 2026-11-29 from rclone's own encryption (`.db.bin` files, which only rclone can open). You deleted the one `.bin` from the first run by hand.
- The twice-a-day job deletes copies older than 60 days, and only after a successful upload, so recent copies always stay. The old unencrypted copies in `DB_Backups/Damianakos` follow the same 60 days: the first run moves the old ones to the Drive bin (kept 30 days, and it still counts toward the 15 GB).
- The job now fails (red, with GitHub's email) when the password secret is missing, the zip or the upload fails, or old copies can't be deleted. Before, it always reported success.
- Publish: installs 7-Zip and uploads a zip while the site is stopped. If that fails, the publish carries on and is marked failed at the end. A new server downloads the newest zip and unzips it as `sqlite.db`.

Your steps:

1. **Done 2026-11-29.** The password is in the `GDRIVE_BACKUP_PASSWORD` secret, the name both workflows now use. GitHub never shows a secret again after it's saved, so keep the password in your password manager too and give the owner a copy. Without it no copy can be opened, so never change or lose it. Letters and digits only: a `'` in it would break the script.
2. **Done 2026-11-29: green**, still with the `.bin` version. The first copy is `sqlite_20261129_132101.db.bin` (about 17 MB). 72 old unencrypted copies (named 16 August to 1 October) went to the Drive bin; the folder held nothing older. The rest go as they pass 60 days, so the old folder is empty by the end of January 2027.
3. **Done 2026-11-29: green.** The zip version was pushed and run by hand, so the first zip is in `Damianakos-encrypted` and 7-Zip is on the server.
4. Empty the Drive bin if you want the space back sooner.
5. Open a copy (below). The Rebuild (item 19) restores from these copies, so this has to work first.
6. Around 28 January 2027 the old `DB_Backups/Damianakos` folder is empty: its newest copies are from 29 November 2026. The job deletes files, not folders, so delete the empty folder by hand then. The two old-folder lines at the end of `dbBackup.yml` can go at the same time. From then on `Damianakos-encrypted` is the only backup folder.

**Open a copy in DBeaver** (this is also the restore test):

- Get the zip: download it from the Drive folder in the browser, or with rclone: `rclone copy gdrive:DB_Backups/Damianakos-encrypted/<name>.zip "$HOME\gymcrm-restore" --config "$HOME\gymcrm-rclone.conf"` (`rclone lsf` with the same folder lists the names). The Drive is the owner's, so the browser needs the owner's sign-in, unless the owner shares the `Damianakos-encrypted` folder with your own Google account once; then it's under "Shared with me".
- Unzip it with 7-Zip: right-click → 7-Zip → Extract Here (on Windows 11, under "Show more options"), then type the password. Windows' own Extract All can't open encrypted zips; 7-Zip or WinRAR can.
- DBeaver: Database → New Database Connection → SQLite → Next → set Path to the `.db` file → Finish. In an SQL editor, `PRAGMA integrity_check;` should answer `ok`.
- When done, delete the zip and the `.db`, and empty the Recycle Bin: they hold members' personal data and medical history. Never put them in the repo folder.

GitHub pauses scheduled workflows in a public repository after 60 days without activity. If that happens, re-enable the backup under Actions.

Scheduled runs start late: since October, 3 to 10 hours after the set 03:00 and 15:00 UTC (GitHub may delay scheduled runs). None were skipped. When you need a fresh copy, as before the Rebuild, run it by hand.

Noticed, not changed: SQLite keeps the newest changes in a side file inside the API container until it merges them into `sqlite.db`, and the backup copies only `sqlite.db`. So a copy taken while the site runs can miss the latest changes, and rarely a copy taken mid-merge is damaged. The publish copy is complete, because it's taken after a clean stop.

## 17. Database files kept out of Docker builds (free)

**Done.** `.dockerignore` now skips `**/*.db`, so a database file is never sent into a Docker build (on the server, the build folder is the one that holds `sqlite.db`).

## 18. Own Google sign-in for the backups (free)

rclone's shared Google sign-in is being retired (no date announced yet); after that, backups would stop. The owner is needed twice: once to add you, once to approve the sign-in.

**Done 2026-11-29.** You created the Desktop client in the Gmail project, enabled the Drive API, and put the new rclone config in the `RCLONE_CONFIG` secret. The project was already published ("In production"), so the sign-in doesn't expire after 7 days. Google's verification isn't needed: an unverified app shows the "Google hasn't verified this app" warning at sign-in and is limited to 100 users, and here only the owner signs in, once. The test run on 2026-11-29 was green: the new sign-in uploaded, and it could see and delete the copies made with the old one.

- Google shows a client secret in full only once, when it's created, and GitHub never shows a secret again. So the `GDRIVE_CLIENT_ID` and `GDRIVE_CLIENT_SECRET` secrets can't be read back as a copy. Keep the ID and secret in your password manager. Both are also inside `gymcrm-rclone.conf`.
- The sign-in keeps working while the backups use it. It ends if the owner removes the app's access in their Google account, or after six months without use (Google then also deletes the client). A change of the owner's Google password doesn't end it.
- That password change does end the app's own email sign-in (Google ends Gmail access on a password change). After one, press the Google button on the admin page again, or the app stops sending emails.
- The steps below stay for the record, in case the sign-in ever has to be redone.

A. **Owner, once:** console.cloud.google.com → the project with the Gmail client → IAM & Admin → IAM → Grant access → your Google address → role Editor (Owner if something stays greyed out for you).

B. **You, in that project:**

1. APIs & Services → Library → "Google Drive API" → Enable.
2. Google Auth Platform → Data Access → Add or remove scopes: the three rclone lists (`docs`, `drive`, `drive.metadata.readonly`) → Save.
3. Audience: if it says "Testing", press Publish app and confirm (in Testing, sign-ins expire after 7 days). If Publish is greyed out, fill in the home page and privacy policy links under Branding first. This screen also covers the Gmail client in the same project.
4. Clients → Create client → Desktop app → Create. Copy the client ID and client secret.

C. **On your PC, with the owner there for the sign-in:**

1. Install rclone: `winget install Rclone.Rclone`, or the Windows zip from rclone.org/downloads.
2. `rclone config --config "$HOME\gymcrm-rclone.conf"` → `n` → name `gdrive` (exactly this) → storage `drive` → paste the client ID and secret → scope `1` (full access) → Enter for the rest → "Use web browser to automatically authenticate?" `y`.
3. In the browser, pick the owner's Google account (the one whose Drive holds `DB_Backups`). On "Google hasn't verified this app": Advanced → Go to … (unsafe) → Allow. Back in the terminal: Shared Drive `n`, keep `y`, quit `q`.
4. Check: `rclone lsd gdrive:DB_Backups --config "$HOME\gymcrm-rclone.conf"` lists `Damianakos`.
5. Copy it for GitHub: `[Convert]::ToBase64String([IO.File]::ReadAllBytes("$HOME\gymcrm-rclone.conf")) | Set-Clipboard`, then update the `RCLONE_CONFIG` secret with it.
6. Run the backup workflow by hand: green, and a new `.zip` file.
7. Keep `gymcrm-rclone.conf` somewhere safe and never in the repo folder: it opens the owner's whole Drive.

Not worth it: a Google button in the admin pages for this. It's needed once (published sign-ins don't expire while the backups use them), the backup runs outside the app, and the app would then hold a key to the owner's whole Drive.

## 19. Server move to Ubuntu 26.04 LTS (free)

DigitalOcean Rebuild: a fresh 26.04 on the same Droplet. It keeps the IP address, so no DNS change at Papaki, but it erases the disk. The publish already sets up an empty server: it installs Docker, gets the code, restores the newest database copy and gets a new certificate.

First:

- Items 16 and 18 working, and a copy tested.
- The publish switched to `docker compose` (v2) and BuildKit: two packages and three lines in `PublishNewApp.yml`. Ubuntu 26.04 has no old `docker-compose`.

Then, in one sitting:

1. Check which key the publish logs in with (the `SSH_PRIVATE_KEY` secret). After a Rebuild, only the SSH key picked when the Droplet was created comes back (DigitalOcean's docs don't spell this out; that's what users report). If GitHub's key was added by hand later, save a copy of `/root/.ssh/authorized_keys` and add it again through the Droplet Console before the first publish. Your own PC will warn that the server's fingerprint changed; `ssh-keygen -R <the IP>` clears that.
2. Run the backup workflow, and download one copy to your PC (outside the repo folder).
3. Take a DigitalOcean snapshot (a few cents a day; delete it once all is well).
4. Rebuild with Ubuntu 26.04 LTS.
5. Run the publish.
6. Check the site, a login, and that the next scheduled backup is green.

A full step-by-step comes before you start.

## 20. Smaller client image (two-stage Dockerfile) (free)

- Stage 1 builds as today (Node, `npm ci`, `vite build`). Stage 2 keeps only the built `dist` folder behind a small web server on port 8080 that answers app pages with `index.html`, so links and refresh keep working.
- The image loses Node, about 280 npm packages and the source code, and uses less memory on the server.
- Nothing else changes, because the app calls `/api/` on its own address.

## 21. Build the API on GitHub too (free, to decide)

- GitHub builds the API image as it does the client, and pushes it to Docker Hub. The server only downloads and starts it: no 3-minute build there, a shorter stop, no memory squeeze during a publish, and going back to the last working version means starting the previous image.
- The keys must not be inside the image. Today the publish writes them into `API/appsettings.json` before building. Instead, the image is built with the placeholders; the publish writes the keys to a file next to `docker-compose.yml` that only root can read, and Docker Compose hands them to the API as environment variables at start (`TokenSettings__SecretKey`, `Gmail__ClientId`, … replace the `appsettings.json` values). No code change.
- The image can then be public like the client's (the code is public anyway). Docker Hub's free plan also has one private repository.

## 22. Shorter publish downtime, test before stopping (free, to decide)

Today the site is down about 4 minutes, mostly while the API builds. Goal: download and check everything while the site still runs (including `nginx -t` on the new nginx), then stop and start in well under a minute. Two ways:

- Item 21, so nothing is built on the server (preferred).
- A 2 GB swap file, so the server can build next to the running site. DigitalOcean's current swap guide covers Droplets and suggests swappiness 10.

## 23. Main CSS without the extra theme (free, suggested)

- `GenericDialogComponent.tsx` imports the whole saga-blue theme (about 223 KB) into the main CSS, on top of the theme each visitor picked. Remove that import and check dialogs in a few themes.
- Optional tidy-up: delete themes you don't offer (56 themes, 29 MB in `Client/public/themes`). Visitors only ever download the one they picked.
