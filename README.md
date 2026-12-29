# OrclGANTT

Personal Windows scheduling with a bilingual English and Bulgarian Ribbon interface. Work locally with one SQLite file per project. No Microsoft Project installation is required to import existing schedules.

[Download the latest Windows release](https://github.com/Oracooll/OrclGANTT/releases/latest) · [Product page](https://gantt.oracooll.com/) · [Страница на български](https://gantt.oracooll.com/?bg)

![Gantt chart with task dependencies](docs/schedule.png)

## Start on Windows x64

1. Install the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10) if necessary.
2. Extract the entire release ZIP to a writable folder and run OrclGANTT.exe. Keep the DLLs and subfolders together.
3. Choose **Try sample** or **File → Open**. Choose **Help → Български** to switch languages.
4. Save to a new .ogantt file. Keep a backup before upgrading. Version 1.0.2 reads earlier project formats. Older versions cannot open 1.0.2 saves. Use Save as to preserve your original.

## Scheduling

- **Task** adds tasks and milestones. Type or use F2 to edit a cell, Enter to confirm or Esc to cancel. Double-click for task details. Enter percentages as whole numbers. Use dd.MM.yyyy for dates.
- Indent beneath the preceding task to create a summary. Fold or expand with the Ribbon. Summary progress is duration-weighted. Link leaf tasks only. Deleting a summary deletes its subtree and associated links.
- Enter predecessor numbers in Links. For example, `2, 4SS+1, 7FF-2` means finish-to-start after task 2, start-to-start one working day after task 4, and finish-to-finish with two working days of lead on task 7. FS, SS, FF and SF are supported.
- Drag a bar to change its earliest start, its right edge to resize it, or Shift-drag from a bar to another task to add an FS link. Other dependencies may constrain the resulting date.
- **Project → Calendar** selects working weekdays and excluded dates. Tasks may override weekdays. Holidays are shared. Use Tracking → Working time for task hours. Chart and dependencies use days. A milestone is a zero-duration event at the start of a working day.
- **Project → Critical path** highlights tasks at or below the critical float threshold. Set a baseline before changing dates. Variance is finish minus baseline finish in calendar days.
- **Format → Columns** sets visibility, order and widths. **Bar styles** sets colours, dimensions, shape and labels in five positions. Narrow bars omit centre text. View settings are saved with the schedule.
- Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+F, Ctrl+Z, Ctrl+Y, Insert, Delete and F2 are supported.

## Обобщение на български

Изберете **Help → Български**, след това **Файл → Пример**. Пишете в клетката или натиснете F2. Двойно щракване отваря подробностите за задачата. В **Проект** са календарът, базовият план и критичният път. В **Формат** настройвате таблицата и лентите. За връзка между задачи задръжте Shift и плъзнете от първата лента върху следващия ред. Запазвайте основния график във формат .ogantt.

## Working with 0.4.0

- **Tracking** lets you set the project start, status date, critical threshold and an optional finish target. Moving the plan leaves actual dates and baselines intact. Save a baseline in a separate slot before rescheduling. Slots 0 through 10 are available.
- Select an individual task and open **Details** to enter deadlines, fixed costs, actual dates and working weekdays. A pause of `2+3` means three working days off after two days of work. Actual dates are recorded separately from forecast dates.
- Use percentage lags such as `1FS-25%` for overlaps relative to predecessor duration. Recurring tasks become individually editable rows. Inserted projects are independent copies.
- **Reports** includes a network diagram, monthly calendar and baseline comparison.

## Ново в 0.4.0

В **Отчитане** задайте дата на състоянието и запазете базов план преди промени. Изберете отделна задача, за да въведете работни дни, паузи, срок и фиксиран разход. В **Отчети** можете да проследите връзките между задачите и да сравните графика с избрания базов план.

[Сравнение с Project 2007 и ограничения](docs/Project-2007-bg.md)

## Working with 0.3.0

- **Data → Copy / Paste** (Ctrl+C / Ctrl+V) exchanges tab-separated leaf tasks with Excel. Paste appends a flat list. Check the header option if you included column names. Use this column order, leaving unused cells blank. Only the task name is required.

| Name | Days | Start | Progress | Links | Notes | Text 1 | Text 2 | Text 3 | Number |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Survey | 3 | 2027-01-04 | 75% | | | Zone A | | | 4 |
| Review | 1 | 2027-01-04 | 0% | 1FS+1 | | Zone A | | | 1 |

Links refer to rows within the copied block. External links, summary rows and additional constraints are excluded. Formula-like text is prefixed with an apostrophe on copy. Use .ogantt for complete data.

- Ctrl-click or Shift-click rows and choose **Data → Bulk edit**. Change progress, duration, colour, start offsets and custom values together. The shift applies to the earliest start in calendar days. Empty fields keep existing values. Link chain follows ID order. Selecting a summary for deletion also removes its descendants.
- **Filter & sort** keeps the original task IDs and sorts within groups. It shows ancestor rows for context. Clear the view before changing outline order. Filter and sort are temporary.
- **Data → Custom fields** names three text fields and one decimal field. Add the columns under Format, then type or use F2 to edit. Format → Save view writes a reusable .ogview template with column choices, labels, colours, field titles and timescale. Loading it keeps the project's work calendar.
- **Format → Timescale** changes the starting weekday, day width and day, week or calendar month headings.
- **Double-click → Constraint** sets an exact start or finish, a lower or upper date bound, or schedules as late as possible within the calculated project finish. Earliest start and predecessor links still apply. The scheduler rejects conflicting dates.
- **File → Print** (Ctrl+P) and **Export PDF** use visible rows, columns and timescale. The A4 landscape PDF embeds lossless images. Its text is not searchable. Large schedules may span multiple pages in both directions. Zoom out before printing to reduce the page count.

## Ново в 0.3.0

В **Данни** можете да поставяте редове от Excel, да свързвате и променяте няколко задачи наведнъж и да филтрирате по статус или поле. Колоните при поставяне са име, дни, начало, процент, връзки, бележки, три текста и число. Номерата на връзките са спрямо поставения блок. В **Формат** се настройват времевата скала и шаблоните. Щракнете два пъти за ограниченията на датите. От **Файл** можете да отпечатате видимия график или да създадете PDF.

## Exchange and limits

MPP and Microsoft Project XML import uses MPXJ.Net. Imported starts are earliest dates. Check schedules after import. Unnamed tasks, resources, summary links, calendars, unsupported constraints, full baseline history, formatting and custom fields are not preserved. Fractional durations round up and lags round to whole working days. Export XML is for interchange of basic tasks, outline and links. Verify dates and progress in the receiving program. There is no MPP writer or resource module. Up to 10,000 rows, 30 indentation levels and 100 calendar years are allowed. Large files may be slow. Do not edit the same file concurrently.

## Updates

Help → Check for updates contacts the public GitHub Releases API only on demand. After confirmation it downloads the matching win-x64 ZIP and compares its SHA-256 digest with GitHub's release metadata before extracting it under %LOCALAPPDATA%\OrclGANTT\Releases. The original installation remains intact. Use Previous versions to select an installed version and reopen the original launcher. The ZIP is not Authenticode signed. No schedules are uploaded.

## Build and test

On Windows with the x64 .NET 10 SDK and access to NuGet and Maven Central:

```powershell
dotnet restore --locked-mode
dotnet build src/OrclGANTT.csproj -o dist -c Release --no-restore
dotnet dist/OrclGANTT.dll --audit
```

After a local build, build/OrclGANTT.cmd opens the selected packaged version or falls back to dist. Run package.ps1 with PowerShell 7 to create the release ZIP. The audit writes audit.log and window previews in the working directory. Set ORCL_TEST_MPP to a test file to include an MPP smoke test. See [Third-party notices](THIRD-PARTY.md).

## 0.5.0 · Calculated fields and threshold indicators

Format → Formula evaluates one arithmetic expression per row. Use Days, Progress, Expected, Slack, Cost, Number and Variance, parentheses and + - * /. Variance defaults to zero without baseline dates. Select Formula or Indicator in Columns or Bar styles.

Формули и графични индикатори. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 0.6.0 · Earned value and actual costs

Tracking → Details records actual cost. Reports → Earned value includes tasks with a budget in the selected baseline. PV accrues evenly over calendar days, EV follows progress. CV = EV − AC, SV = EV − PV, CPI = EV / AC, SPI = EV / PV and EAC = budget / CPI. Missing costs and undefined ratios show a dash.

Анализ на усвоената стойност и реалните разходи. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 0.7.0 · Custom table reports and CSV export

Reports → Design report saves up to ten ordered columns, title, summary and visibility choices. Open My report to jump to a task or export a UTF-8 semicolon CSV. Spreadsheet formula prefixes are quoted as text. Also widens the cost analysis table.

Редактор на таблични отчети и износ в CSV. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 0.8.0 · Linked subprojects with controlled refresh

Project → Link project appends a copy and stores its source path. Select its summary and choose Refresh source to replace child rows from disk under the current calendar. Detach keeps a local copy. Refresh refuses cross-boundary dependencies. No background sync or write-back. Detach before sharing to remove the source path.

Свързани подпроекти с опресняване по избор. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 0.9.0 · Task shifts and elapsed durations

Tracking → Working time assigns a duration in hours, one shift per working day and a partial last shift. Elapsed starts at midnight and includes weekends and holidays. Editing Days retains the final shift length. Dependencies, chart scale, float and XML exchange still operate in whole days. Use .ogantt for shifts.

Работни смени и непрекъснати интервали. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 1.0.0 · Schedule automation and project checks

Project → Check project lists isolated tasks, missed deadlines, slippage and incomplete tracking data. Select a row to jump to the task. Review suggestions before changing the schedule.

For unattended runs use .NET 10 Desktop on Windows x64. Run from the extracted folder. Input accepts .ogantt, .mpp or Project XML. Exit status 0 means success, 1 means an error. Choose a new output file for every run. CSV uses the report columns across the project with the saved summary option. Interactive filters are not applied.

```powershell
dotnet OrclGANTT.dll --batch validate plan.ogantt
dotnet OrclGANTT.dll --batch convert original.mpp imported.ogantt
dotnet OrclGANTT.dll --batch issues plan.ogantt review.csv
dotnet OrclGANTT.dll --batch csv plan.ogantt report.csv
dotnet OrclGANTT.dll --batch xml plan.ogantt exchange.xml
```

Versions follow 1.0.0, 1.0.1 through 1.0.999, then 1.1.0. Keep .ogantt as the editable master. No resource module, VBA, COM or MPP writer.

Автоматизация и проверка на графици. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 1.0.1 · Hourly scheduling and Gantt timescale

1. Back up your original .ogantt file. Existing schedules retain daily calculation unless hourly scheduling is selected or an hour lag is entered.
2. Select **Tracking → Project options → Hourly scheduling**. Select each task and use **Tracking → Working time** for duration, shift start and shift length. For example, enter 2.5 hours for preparation and 3 for review, both with an 08:00 shift of 8 hours.
3. Link the review to task 1 with **1FS+2h**. It starts at 12:30 and ends at 15:30 on the same working day. Use FS, SS, FF or SF. Signed whole hours, working days and percentages are supported. An hour lag enables minute calculation for the whole schedule while that link exists.
4. Choose **View → Hourly** for the chart. The timescale alone does not change calculation. Format → Columns offers Start time, Finish time, Slack hours and Free hours.

Each task has one daily shift. Pauses and date constraints are day based. Calendars, intra-day starts, baseline times and splits may differ after Project XML or MPP import. Imported tasks with a partial day or an hourly link enable minute calculation. Keep .ogantt as your master. MPP import only.

Почасово планиране и часова скала на Гант. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 1.0.2 · Direct task entry and drag-and-drop scheduling

- Click a blank Name cell and type. Enter creates a task and moves down. Tab moves across fields. F2 edits a value. Esc cancels an edit. Double-click a task or its Gantt row for details. Paste a list of names into a blank row with Ctrl+V. New rows append to the outline. Clear filters and sorting to show the entry area and reorder tasks.
- Drag a task name or number left or right to outdent or indent. Drag it up or down to move the task and its children before or after a target. Drag a bar vertically to reorder or horizontally to move it. The right edge resizes the task by days. Shift-drag a bar to link tasks. Constraints and predecessors still apply. Ctrl+Z undoes a change.
- Drag the divider to resize the table and chart. Double-click it to restore the proportions. Scroll either pane vertically to move both. Shift + wheel scrolls only the pane under the pointer horizontally.
- Hold the middle mouse button and drag in either pane to pan. Both panes follow vertically. Release the button or press Esc to stop.
- Right-click a cell, row number, column heading, empty row, task bar, dependency arrow, chart background or timescale for local commands. Right-click a selected task to keep a multiple selection. Copy and Paste work on tasks, while Copy cell and Paste into cell work on one field.
- Ctrl + wheel zooms the chart around the pointer and returns to automatic tiers. Year, quarter/month/week and grouped days adapt to zoom. Hourly uses year, date and hours. Set the middle tier, days per column and weekend shading in Format → Timescale.
- **Project → Project information** stores the title, manager, scheduling direction, start or finish, current and status dates, informational priority, and calendar in this project. New projects use Monday–Friday and skip Bulgarian public holidays by default. Existing files retain their previous options. Choose Working days or Calendar days for the project. Double-click a task to override it. Elapsed tasks always run continuously.
- **Project → BG holidays** retrieves national public holidays by project year from [Nager.Holidays](https://nagerholidays.com/api). Review and apply the dates to save them in the project. Leave the exclusion option off for shading only. The offline Bulgarian calendar uses rules from 2017, Orthodox Easter and known exceptions for the euro changeover. Check newly announced exceptions and add manual dates under Project → Calendar.

Директно въвеждане и преместване на задачи с мишката. Преди запис направете резервно копие. Старите версии не отварят новите записи.

## 1.0.3 · Middle-button panning and context menus

Hold the middle button and drag either pane. Right-click a bar, column or arrow to edit it.

[План за следващите версии](docs/Roadmap-bg.md)

## 1.0.4 · Column order and automatic widths

Right-click a heading to move the column or fit its width to the listed tasks. AutoFit all columns updates the entire table in one step. Tasks outside the viewport count, while filtered and collapsed rows are excluded. Widths stay within 36–600 device-independent pixels. Undo reverses each change.

## 1.0.5 · Insert below, duplicate tasks and edit notes

Right-click a task to edit its notes. Use Insert to duplicate a task or add a new one below an entire group. Use the default unsorted, unfiltered view with one local task selected. The duplicate keeps incoming links, planned cost, constraints and notes. Progress, actual dates, actual costs and baselines are cleared. Existing successors still point to the original.

## 1.0.6 · Preview and paste Excel cells

Select the top-left cell of an existing task and press Ctrl+Shift+V. Review the old and new values before applying the block. Undo restores all cells in one step. Use Data → Paste cells or the cell context menu. Ctrl+V still appends tasks. Copy a rectangular range without headers. The paste follows the listed rows and visible column order, including tasks outside the viewport. Blank source cells leave existing values unchanged. Nonempty cells over read-only fields, irregular rows or blocks outside the existing table are rejected. Use ISO dates or day-month-year dates. Start sets the earliest permitted date. Dependencies can shift the scheduled result.

## 1.0.7 · Move adjacent tasks and groups together

Select adjacent tasks at the same outline level and drag a selected task name or bar vertically. Move up and Move down also move entire groups, keeping dependencies attached. Use Shift in the table or Ctrl to select. Clear filters and sorting first. Disjoint selections and drops inside a selected group are ignored. One Undo reverses the entire move.

## 1.0.8 · Individual bar labels and colours

Right-click a task and choose Format bar. Choose each of the five labels independently or restore the project style. Choose Default to follow the project setting or None to hide a label. Short bars move the centre label beside the bar. Projects with task-specific labels require 1.0.8 or later. Keep a backup for older versions.

## 1.0.9 · Split and join bars with Alt-drag

Alt-drag from the first paused day to the resume date. Drag an existing gap with Alt to move it or drop it at the start to join the parts. Esc cancels. Use one whole-day task. Milestones, summaries, continuous and clock-based tasks are excluded.

## 1.0.10 · Edit dependencies in a table

Use Project → Link to edit predecessors, dependency types and signed lags. Select a task to highlight its direct predecessors in amber and successors in light blue. Double-click the table cells. Choose FS, SS, FF or SF and enter signed whole days, hours or percentages. Circular dependencies list the task IDs in order.

## 1.0.11 · Split shifts and date exceptions

Use Working time to define several intervals per day. Weekday rules and date exceptions override the default shift on working days. One line per rule, for example *=08:00-12:00,13:00-17:00 or 5=08:00-12:00 or 2027-01-07=08:00-11:00. Days run from Monday (1) to Sunday (7). Rules apply to working dates only. Existing shift length converts days to effort. Individual intervals require 1.0.11 or newer.

## 1.0.12 · Progress lines and hourly variance

Set a status date to compare progress, add hourly variance columns and filter delayed tasks. Time variance is elapsed clock time and needs an hourly baseline. New clock baselines and variance columns require 1.0.12 or newer.

## 1.0.13 · Page setup and print preview

Preview pages before printing or exporting to PDF. Choose A3 or A4, a date range, a legend and a horizontal page count. The date range clips the chart only. The PDF contains raster pages. Physical printer margins depend on the driver.

## 1.0.14 · MPP and XML exchange reports

Review recalculated dates, skipped links and calendar limitations before accepting an import or exporting XML. Only the interactive workflow shows the report. The comparison covers start and finish dates, not exact times. MPP is read-only.

## 1.0.15 · Recovery and save conflicts

Recover unsaved work on startup and choose how to handle external edits. Replacing an existing project keeps a backup. Local snapshots run every 30 seconds for committed edits in %LOCALAPPDATA%/OrclGANTT/Recovery. Restore a backup by copying the adjacent .bak file to a new .ogantt name. Backups and recovered copies are retained until manually removed.

## 1.0.16 · Large schedules and keyboard navigation

Use Ctrl+Home and Ctrl+End for the first and last visible tasks, F5 to locate a bar and Ctrl plus or minus to zoom. The schedule limit is 10,000 tasks. Calendar calculations are optimized for links sharing a calendar. Display tests use simulated render scales.

## 1.0.17 · Restore a backup

Choose File → Restore backup to open a .bak or .recovered file as an unsaved project. Check the task count and save under a separate name.

## 1.0.18 · Go to task ID

Use Ctrl+G or View → Go to ID to select a visible task and show its bar. Sorting and filters are preserved.

## 1.0.19 · Find next and previous

Use Ctrl+F to search visible tasks or the entire project. F3 repeats the search and Shift+F3 goes back. Cancel preserves filters. Revealing a hidden match may clear filters and expand groups.

## 1.0.20 · Go to date

Choose View → Go to date or right-click the timescale to center a day in the chart. Only dates in the chart range can be selected.

## 1.0.21 · Preview updates

Check the installed version, release notes and download size before confirming an update. Close or press Escape to cancel.

## 1.0.22 · Recent projects

Reopen one of the ten most recent project files from File → Recent projects. Only local project paths are kept in the current Windows profile. Clear list preserves the files.

## 1.0.23 · Fit schedule

Use View → Fit schedule to fit visible tasks, baseline dates and deadlines into the timeline. Long labels can extend beyond the edges. At minimum zoom a very long project still needs scrolling.

## 1.0.24 · Fit bar labels

Fit schedule now reserves space for side labels and progress outside short bars. In narrow panes the dates take priority.

## 1.0.25 · Fit selected tasks

Use View → Fit selection or the context menu to zoom to a single task or several selected rows. Other rows stay visible.

## 1.0.26 · Retry temporary update locks

When Windows briefly locks an extracted update, the installer retries the final folder move up to four times. This applies to subsequent updates initiated from this version.

## 1.0.27 · Selection dates

Select multiple rows to see their count and date range on the right of the status bar. Summary rows count once and blank rows are ignored.

## 1.0.28 · Filter by date range

Select Data → Filter & sort to show tasks overlapping a date range. Start and end are inclusive. The filter compares scheduled dates, including intervening breaks.

## 1.0.29 · Quick date filters

In the filter dialog choose today, this week, next week or this month relative to the project current date. Weeks run from Monday to Sunday. Apply saves the chosen dates for the current view.

## 1.0.30 · View active filters

The chart heading shows the active period and row count. Hover for filter details or clear the view in one click. The row count includes visible summaries.

## 1.0.31 · Print the filtered period

Use filter dates in Page setup to copy the visible date range into print preview or PDF. Clearing the print dates leaves the current filter intact.

## 1.0.32 · Print selected tasks

Print or export just the selected rows in their current order with original task IDs. Page setup shows the selection count and disables this option when nothing is selected.

## 1.0.33 · Choose print page order

Print all task rows for each time period before moving to the next period, or keep the original horizontal order. Preview and PDF use the same page order as printing.

## 1.0.34 · Print a page range

Enter a page number or an inclusive range in Page setup for preview, printing and PDF. Original page numbers are preserved. Leave the field blank for all pages.

## 1.0.35 · Freeze task columns

Right-click a task column header to freeze through that field or keep only row numbers fixed. The setting lasts until you open another project. Narrow panes keep room for scrolling.

## 1.0.36 · Edit column properties

Right-click a task column header to set an exact width and a custom title for the grid and printout. Clear the title to restore the default. Older versions can discard custom titles on save.

## 1.0.37 · Align column values

Choose left, center or right alignment for each task column in the grid and printout. Alignment is saved in the project. Older versions can discard it on save.

## 1.0.38 · Filter by exact value

Match a whole cell value from the context menu or the filter dialog, including empty cells. Partial matching remains the default. Exact matches ignore case.

## 1.0.39 · Exclude matching values

Exclude a value from the cell menu or invert a text match while keeping date and status filters. For nonempty cells, use exact match and exclude matches with the value left blank.

## 1.0.40 · Filter by start, finish or deadline

Choose which date to compare with the selected period, or show all overlapping tasks. Both boundaries are inclusive. Tasks without a deadline are omitted from deadline ranges.

## 1.0.41 · Clear filters and sorting separately

Keep the current task order when clearing filters, or restore ID order without losing filters. Right-click a task column header to find both commands.

## 1.0.42 · Sort tasks by two fields

Choose a second field and direction to break ties within each summary task. For example, sort by start date and then by duration in descending order.

## 1.0.43 · Correct date and number sorting

Remaining days, late dates, costs, hours and variances now sort by their values in both sort fields. For example, 2 remaining days precede 12 in ascending order.

## 1.0.44 · Find tasks with missing links

Filter tasks without predecessors, without successors or without any dependencies. Links to tasks hidden by other filters still count.

## 1.0.45 · Navigate linked tasks

Right-click a task or its bar to jump to a predecessor or successor by name and link type. Hidden targets are marked and disabled to preserve filters and collapsed groups.

## 1.0.46 · Select a dependency chain

Select the current task and its direct and indirect predecessors, successors or both from the grid or bar menu. Hidden tasks are traversed but remain unselected.

## 1.0.47 · Colour selected bars

Set a shared colour for selected task bars and milestones while preserving individual labels. Undo the group change in one step. Critical path highlighting takes priority.

## 1.0.48 · Label selected bars

Edit all five label positions for selected tasks together while preserving individual colours. Keep existing is the default for each position.

## 1.0.49 · Copy and paste bar formatting

Copy the individual colour and labels from a task and paste them onto one or more bars in the same project. The system clipboard and schedule data stay unchanged.

## 1.0.50 · Choose milestone symbols

Choose diamonds, circles or squares for project milestones in Bar styles. The print legend follows the symbol. Existing projects default to diamonds. Older versions can discard this setting on save.

## 1.0.51 · Set weekend and holiday shading

Set the colour and intensity of weekends and public holidays in the daily Gantt view. The setting is saved in each project. Older versions can discard it on save.

## 1.0.52 · Style date lines

Right-click the chart background to set visibility and colours for the current date and progress lines. The progress line requires a status date. Older versions can discard custom colours on save.

## 1.0.53 · Style dependency arrows

Right-click the chart background to choose solid, dashed or dotted dependencies and set their thickness. Arrowheads remain solid. Older versions can discard custom line styles on save.

## 1.0.54 · Highlight links between critical tasks

Optionally use the critical path colour for arrows between two critical tasks. Both endpoints must be critical. This visual rule does not identify driving dependencies.

## 1.0.55 · Show task details on hover

Hover over a task, summary or milestone to see dates, duration and progress, including times for hourly tasks. The tooltip also shows deadlines and public holidays when present.

## 1.0.56 · Inspect dependency arrows

Hover over an arrow to see the linked tasks, dependency type and lag, including overlapping links. Up to five links are listed at once. Bars take priority.

## 1.0.57 · Edit arrow type and lag

Right-click an arrow to choose its dependency type, lag and unit while keeping both task IDs fixed. Use the predecessor table to change the linked tasks.

## 1.0.58 · Jump to arrow endpoints

Right-click a dependency arrow to select its predecessor or successor and reveal the bar. Overlapping links appear in separate groups.

## 1.0.59 · Link parallel tasks

Connect the first selected task to all others or all others to the last task by ID. Existing links keep their types and lags. Summary tasks are skipped.

## 1.0.60 · Unlink selected tasks

Remove dependencies between selected tasks in one step and keep links to all other tasks. The command shows the number of affected links before you use it.

## 1.0.61 · Set progress in one click

Choose 0, 25, 50, 75 or 100 percent for selected tasks from the row or bar context menu. Tasks with an actual finish require 100 percent. Summaries are skipped.

## 1.0.62 · Set deadlines on selected tasks

Set or explicitly remove a deadline on selected tasks without moving scheduled dates. Summaries are skipped and the group change can be undone in one step.

## 1.0.63 · Compare finish dates with deadlines

Show calendar days early or late using the actual finish when available and the scheduled finish otherwise. Projects using Deadline variance require version 1.0.63 or later.

## 1.0.64 · Review deadlines in a dedicated table

Choose the deadline table in Reports or the column menu to compare deadlines, variance, finish dates and progress. Saving with this table requires version 1.0.63 or later to reopen the project.

## 1.0.65 · Switch between entry and variance tables

Use the column header menu to restore entry columns or compare scheduled and baseline dates. A check mark indicates an exact match to a table layout.

## 1.0.66 · Save named task tables

Save the current task columns, widths and order under a name and restore them from the column header menu. Projects with named tables require version 1.0.66 or later. Titles and alignment are shared.

## 1.0.67 · Manage saved tables

Rename, update or remove named tables while keeping the active columns intact. The dialog previews the saved fields and widths.

## 1.0.68 · Search column values

Search distinct values from a column header and include or exclude one exact value. Dates, status and sorting stay in effect.

## 1.0.69 · Clear individual filters

Remove only the date, status or value condition from the column header menu. Both sort keys and all other filters stay active.

## 1.0.70 · Import a table from a view

Copy a single column layout from an .ogview file under a new name. Loading a view preserves saved project tables.

## 1.0.71 · Saved project filters

Save a filter and its sorting under a name and restore it from the grid menu. Dates remain fixed. Projects with saved filters require version 1.0.71 or later.

## 1.0.72 · Relative dates in saved filters

Recalculate today, this week, next week or this month when applying a saved filter. Projects with relative filters require version 1.0.72 or later.

## 1.0.73 · Copy the grid for Excel

Copy selected or visible rows with the displayed columns, optionally including headers. Task IDs, summaries and custom headers are preserved.

## 1.0.74 · Outline keyboard shortcuts

Use Alt+Shift with up or down to move tasks and left or right to change outline level. Shortcuts follow the same selection and filter rules as the ribbon.

## 1.0.75 · Fill selected tasks

Fill text, progress, deadline or cost down or up in visible order. Ctrl+D fills down. Summary rows are skipped and one undo restores the entire edit.

## 1.0.76 · Progress fill styles

Choose a full bar, a middle or bottom line, or hide progress fill without hiding labels. Screen and print legends follow the setting.

## 1.0.77 · Baseline bar formatting

Choose the colour and thickness of baseline bars from the chart menu. The legend omits the baseline when no comparison bars are shown.

## 1.0.78 · Deadline marker options

Show all deadline markers, only missed deadlines or none. Choose separate colours for on-time and late tasks. Finishing on the deadline day counts as on time.

## 1.0.79 · Grid settings

Control row lines, table column dividers and calendar intervals separately. Choose a grid colour. Open grid settings from a column header or chart background.

## 1.0.80 · ISO week numbers

Show dates, ISO numbers or both on the middle week tier for Monday-based weeks. Narrow combined labels show only the number.

## 1.0.81 · Weekday labels

Display day numbers, two-letter weekday names or both on the daily timescale. Combined labels need at least 36 pixels per day.

## 1.0.82 · Centre label contrast

Adjust the centre label automatically for light and dark bar fills or force black or white text. Automatic contrast accounts for the completed portion of each task.

## 1.0.83 · Task text styles

Set individual text colours and bold formatting for summaries and milestones from a column header. Printing and automatic column sizing use the selected styles.

## 1.0.84 · Conditional task text

Highlight critical, overdue, delayed or completed tasks or missed deadlines in the table and printout. Other tasks remain visible and summaries keep their style.

## 1.0.85 · Show outline level

Choose the visible outline depth from View or the task menu and preview the row count. Sorting is preserved. Clear active filters to change the outline depth.

## 1.0.86 · Reveal only the matching branch

Finding a hidden task or jumping from a report expands only its parents and keeps sorting. A single undo restores all affected groups.

## 1.0.87 · Find by field

Search notes, custom fields and other task values with exact or case-sensitive matching. F3 and Shift+F3 reuse the selected options.

## 1.0.88 · Replace text with preview

Use Ctrl+H to preview replacements in task names, notes or custom text fields before applying them. Limit changes to selected or visible tasks or choose the entire project. One undo restores every replacement.

## 1.0.89 · Choose replacements

Check individual preview rows to control which replacements are applied. The counter shows the number selected and the total. Empty selections leave the project unchanged.

## 1.0.90 · Task indicators

Insert the Task indicators column to see notes, constraints, splits and deadlines. Hover for details. Projects using this field require version 1.0.90 or later.

## 1.0.91 · Task review filters

Filter for tasks with notes, constraints, splits, deadlines or issues from the project check. Projects saving these new filters require version 1.0.91 or later.

## 1.0.92 · Progress update methods

Update planned percentages or mark only tasks due by the status date as complete. Choose selected, visible or all tasks. Higher progress and actual dates are preserved.

## 1.0.93 · Preview tracking changes

Preview changed dates and percentages before updating progress or rescheduling unfinished work. The preview includes shifts in dependent tasks outside the selection.

## 1.0.94 · Selective baselines

Set or clear the active baseline for selected, visible or all rows. Fill missing entries without overwriting existing ones. Replacing or clearing stored dates requires confirmation.

## 1.0.95 · Copy baseline

Copy stored dates, duration and cost to another baseline without switching the active one. Rows without source data are skipped. Confirm overwrites.

## 1.0.96 · Compare baselines

Compare two baseline date ranges for visible tasks under Tracking. Differences use calendar days. Apply jumps to the selected task.

## 1.0.97 · Deadline offsets

Set deadlines from the start or finish of each selected task via the context menu. Offsets use calendar days once and produce fixed dates.

## 1.0.98 · Filter dependency arrows

Use Dependency arrows to show one link type or links between critical tasks only. Filters affect display and printing only. Older versions can discard these preferences.

## 1.0.99 · Summary bar shapes

Choose a bracket, a thin line or a rounded bar for summaries in Bar styles. The screen legend follows the shape. Older versions can discard this setting.

## 1.0.100 · Searchable shortcut guide

Press F1 or open Help and Shortcuts to search for keyboard commands and mouse gestures. Finish editing a cell before using task shortcuts.

## 1.0.101 · Compact ribbon and themes

The tabs share the title row. Use the theme button next to the window controls for Light, Dark or System. Ctrl+F1 collapses the ribbon and » lists every command on the current tab. New schedules use 28 px rows. Existing row settings are preserved. The theme is stored locally.
