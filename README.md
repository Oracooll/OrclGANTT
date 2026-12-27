# OrclGANTT

Personal Windows scheduling with a bilingual English and Bulgarian Ribbon interface. Work locally with one SQLite file per project. No Microsoft Project installation is required to import existing schedules.

[Download the latest Windows release](https://github.com/Oracooll/OrclGANTT/releases/latest) · [Oracooll projects](https://www.oracooll.com/)

![Gantt chart with task dependencies](docs/schedule.png)

## Start on Windows x64

1. Install the [Microsoft .NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10) if necessary.
2. Extract the entire release ZIP to a writable folder and run OrclGANTT.exe. Keep the DLLs and subfolders together.
3. Choose **Try sample** or **File → Open**. Choose **Help → Български** to switch languages.
4. Save to a new .ogantt file. Keep a backup before upgrading. The 0.2 format reads 0.1 files, but 0.1 cannot read 0.2 saves.

## Scheduling

- **Task** adds tasks and milestones. Double-click a cell to edit its value, Enter to confirm or Esc to cancel. F2 opens all task details. Enter percentages as whole numbers. Use dd.MM.yyyy for dates.
- Indent beneath the preceding task to create a summary. Fold or expand with the Ribbon. Summary progress is duration-weighted. Link leaf tasks only. Deleting a summary deletes its subtree and associated links.
- Enter predecessor numbers in Links. For example, `2, 4SS+1, 7FF-2` means finish-to-start after task 2, start-to-start one working day after task 4, and finish-to-finish with two working days of lead on task 7. FS, SS, FF and SF are supported.
- Drag a bar to change its earliest start, its right edge to resize it, or Shift-drag from a bar to another task to add an FS link. Other dependencies may constrain the resulting date.
- **Project → Calendar** selects working weekdays and excluded dates. One project calendar, whole working days and eight hours per day. A milestone is a zero-duration event at the start of a working day.
- **Project → Critical path** highlights tasks with zero total float. The reverse pass uses the latest project finish. Set a baseline before changing dates. Variance is finish minus baseline finish in calendar days.
- **Format → Columns** sets visibility, order and widths. **Bar styles** sets colours, dimensions, shape and labels in five positions. Narrow bars omit centre text. View settings are saved with the schedule.
- Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+F, Ctrl+Z, Ctrl+Y, Insert, Delete and F2 are supported.

## Обобщение на български

Изберете **Help → Български**, след това **Файл → Пример**. За редакция щракнете два пъти върху клетка или натиснете F2. В **Проект** са календарът, базовият план и критичният път. В **Формат** настройвате таблицата и лентите. За връзка между задачи задръжте Shift и плъзнете от първата лента върху следващия ред. Запазвайте основния график във формат .ogantt.

## Exchange and limits

MPP and Microsoft Project XML import uses MPXJ.Net. Imported starts are earliest dates. Check schedules after import. Unnamed tasks, resources, summary links, calendars, advanced constraints, imported baselines, formatting and custom fields are not preserved. Fractional durations round up and lags round to whole working days. Export XML is for interchange of basic tasks, outline and links. Verify dates and progress in the receiving program. There is no MPP writer or resource module. Up to 10,000 rows, 30 indentation levels and 100 calendar years are allowed. Large files may be slow. Do not edit the same file concurrently.

## Updates

Help → Check for updates contacts the public GitHub Releases API only on demand. After confirmation it downloads the matching win-x64 ZIP and compares its SHA-256 digest with GitHub's release metadata before extracting it under %LOCALAPPDATA%\OrclGANTT\Releases. The original installation remains intact. Use Previous versions to select an installed version and reopen the original launcher. The ZIP is not Authenticode signed. No schedules are uploaded.

## Build and test

On Windows with the x64 .NET 10 SDK and access to NuGet and Maven Central:

```powershell
dotnet restore --locked-mode
dotnet build src/OrclGANTT.csproj -o dist -c Release --no-restore
dotnet dist/OrclGANTT.dll --audit
```

The audit writes audit.log and window previews in the working directory. Set ORCL_TEST_MPP to a test file to include an MPP smoke test. See [Third-party notices](THIRD-PARTY.md).

