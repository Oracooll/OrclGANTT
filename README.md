# OrclGANTT

Personal Windows scheduling with a bilingual English and Bulgarian Ribbon interface. Work locally with one SQLite file per project. No Microsoft Project installation is required to import existing schedules.

[Download the latest Windows release](https://github.com/Oracooll/OrclGANTT/releases/latest) · [Product page](https://gantt.oracooll.com/) · [Страница на български](https://gantt.oracooll.com/?bg)

![Gantt chart with task dependencies](docs/schedule.png)

## Start on Windows x64

1. Install the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10) if necessary.
2. Extract the entire release ZIP to a writable folder and run OrclGANTT.exe. Keep the DLLs and subfolders together.
3. Choose **Try sample** or **File → Open**. Choose **Help → Български** to switch languages.
4. Save to a new .ogantt file. Keep a backup before upgrading. Version 1.0.0 reads earlier project formats. Older versions cannot open 1.0.0 saves. Use Save as to preserve your original.

## Scheduling

- **Task** adds tasks and milestones. Double-click a cell to edit its value, Enter to confirm or Esc to cancel. F2 opens all task details. Enter percentages as whole numbers. Use dd.MM.yyyy for dates.
- Indent beneath the preceding task to create a summary. Fold or expand with the Ribbon. Summary progress is duration-weighted. Link leaf tasks only. Deleting a summary deletes its subtree and associated links.
- Enter predecessor numbers in Links. For example, `2, 4SS+1, 7FF-2` means finish-to-start after task 2, start-to-start one working day after task 4, and finish-to-finish with two working days of lead on task 7. FS, SS, FF and SF are supported.
- Drag a bar to change its earliest start, its right edge to resize it, or Shift-drag from a bar to another task to add an FS link. Other dependencies may constrain the resulting date.
- **Project → Calendar** selects working weekdays and excluded dates. Tasks may override weekdays. Holidays are shared. Use Tracking → Working time for task hours. Chart and dependencies use days. A milestone is a zero-duration event at the start of a working day.
- **Project → Critical path** highlights tasks at or below the critical float threshold. Set a baseline before changing dates. Variance is finish minus baseline finish in calendar days.
- **Format → Columns** sets visibility, order and widths. **Bar styles** sets colours, dimensions, shape and labels in five positions. Narrow bars omit centre text. View settings are saved with the schedule.
- Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+F, Ctrl+Z, Ctrl+Y, Insert, Delete and F2 are supported.

## Обобщение на български

Изберете **Help → Български**, след това **Файл → Пример**. За редакция щракнете два пъти върху клетка или натиснете F2. В **Проект** са календарът, базовият план и критичният път. В **Формат** настройвате таблицата и лентите. За връзка между задачи задръжте Shift и плъзнете от първата лента върху следващия ред. Запазвайте основния график във формат .ogantt.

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
- **Data → Custom fields** names three text fields and one decimal field. Add the columns under Format, then use F2 or double-click to edit. Format → Save view writes a reusable .ogview template with column choices, labels, colours, field titles and timescale. Loading it keeps the project's work calendar.
- **Format → Timescale** changes the starting weekday, day width and day, week or calendar month headings.
- **F2 → Constraint** sets an exact start or finish, a lower or upper date bound, or schedules as late as possible within the calculated project finish. Earliest start and predecessor links still apply. The scheduler rejects conflicting dates.
- **File → Print** (Ctrl+P) and **Export PDF** use visible rows, columns and timescale. The A4 landscape PDF embeds lossless images. Its text is not searchable. Large schedules may span multiple pages in both directions. Zoom out before printing to reduce the page count.

## Ново в 0.3.0

В **Данни** можете да поставяте редове от Excel, да свързвате и променяте няколко задачи наведнъж и да филтрирате по статус или поле. Колоните при поставяне са име, дни, начало, процент, връзки, бележки, три текста и число. Номерата на връзките са спрямо поставения блок. В **Формат** се настройват времевата скала и шаблоните. Натиснете F2 за ограниченията на датите. От **Файл** можете да отпечатате видимия график или да създадете PDF.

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
