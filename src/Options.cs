using System.Windows;
using System.Windows.Controls;
using System.IO;
using System.Globalization;
namespace OrclGANTT;
public static class L
{
    internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrclGANTT");
    static readonly string LanguageFile=Path.Combine(Home,"language.txt");
    public static bool Bg=File.Exists(LanguageFile)?File.ReadAllText(LanguageFile).Trim()=="bg":CultureInfo.CurrentCulture.TwoLetterISOLanguageName=="bg";
    public static string T(string en,string bg)=>Bg?bg:en;
    public static void Set(bool bg){Directory.CreateDirectory(Home);File.WriteAllText(LanguageFile,bg?"bg":"en");Bg=bg;}
    static readonly Dictionary<string,string> Texts=new()
    {
        ["Data"]="Данни",
["Copy"]="Копирай",
["Paste"]="Постави",
["Paste cells"]="Постави клетки",
["Bulk edit"]="Групова промяна",
["Filter & sort"]="Филтър и ред",
["Clear view"]="Изчисти",
["Custom fields"]="Мои полета",
["Save view"]="Запиши изглед",
["Load view"]="Зареди изглед",
["Print"]="Печат",
["Export PDF"]="Експорт PDF",
["Output"]="Изход",
["Constraint"]="Ограничение",
["Constraint date"]="Дата на ограничението",
["Flexible"]="Без допълнително условие",
["As late as possible"]="Възможно най-късно",
["Must start on"]="Начало точно на",
["Must finish on"]="Край точно на",
["Start no earlier than"]="Начало не по-рано от",
["Start no later than"]="Начало не по-късно от",
["Finish no earlier than"]="Край не по-рано от",
["Finish no later than"]="Край не по-късно от",
["Text 1"]="Текст 1",
["Text 2"]="Текст 2",
["Text 3"]="Текст 3",
["Number"]="Число",
["Status"]="Състояние",
["All"]="Всички",
["Incomplete"]="Незавършени",
["In progress"]="В изпълнение",
["Descending"]="Низходящо",
["Sort by"]="Сортиране по",
["Contains"]="Съдържа",
["Field"]="Поле",
["Daily"]="Дневен",
["Weekly"]="Седмичен",
["Monthly"]="Месечен",
["Auto"]="Автоматичен",
["First day"]="Първи ден",
["Pixels per day"]="Пиксели на ден",
["Templates"]="Шаблони",
["Copy and paste"]="Копиране и поставяне",
["Link chain"]="Свържи поред",
["Overdue"]="Просрочени",
["Rows"]="Редове",
        ["File"]="Файл",
        ["Task"]="Задача",
        ["View"]="Изглед",
        ["Project"]="Проект",
        ["Format"]="Формат",
        ["Help"]="Помощ",
        ["Shortcuts"]="Бързи клавиши",
        ["New"]="Нов",
        ["Open"]="Отвори",
        ["Restore backup"]="Възстанови копие",
        ["Recent projects"]="Последни проекти",
        ["Save"]="Запиши",
        ["Save as"]="Запиши като",
        ["Sample"]="Пример",
        ["Export XML"]="Експорт XML",
        ["Exchange"]="Обмен",
        ["Explore"]="Преглед",
        ["Insert"]="Вмъкване",
        ["Add task"]="Добави задача",
        ["Milestone"]="Етап",
        ["Selection"]="Избор",
        ["Edit"]="Промени",
        ["Delete"]="Изтрий",
        ["Progress"]="Напредък",
        ["Complete"]="Завърши",
        ["History"]="История",
        ["Undo"]="Отмени",
        ["Redo"]="Повтори",
        ["Timescale"]="Мащаб",
        ["Days"]="Дни",
        ["Weeks"]="Седмици",
        ["4 weeks"]="4 седмици",
        ["Navigate"]="Навигация",
        ["Project start"]="Начало",
        ["Go to task"]="Към задача",
        ["Go to ID"]="Към номер",
        ["Go to date"]="Към дата",
        ["Fit schedule"]="Побери графика",
        ["Fit selection"]="Побери избора",
        ["Outline"]="Структура",
        ["Indent"]="Навътре",
        ["Outdent"]="Навън",
        ["Fold"]="Свий / Разгъни",
        ["Expand all"]="Разгъни всички",
        ["Show level"]="До ниво",
        ["Collapse all"]="Свий всички",
        ["Schedule"]="График",
        ["Calendar"]="Календар",
        ["Baseline"]="Базов план",
        ["Set baseline"]="Запази план",
        ["Copy baseline"]="Копирай план",
        ["Clear baseline"]="Изчисти план",
        ["Critical path"]="Критичен път",
        ["Chart"]="Диаграма",
        ["Bar styles"]="Стил на лентите",
        ["Grid"]="Таблица",
        ["Columns"]="Колони",
        ["Links"]="Връзки",
        ["Language"]="Език",
        ["Updates"]="Обновления",
        ["Check for updates"]="Провери за обновления",
        ["Name"]="Задача",
        ["Start"]="Начало",
        ["Finish"]="Край",
        ["Notes"]="Бележки",
        ["Slack"]="Резерв",
        ["Variance"]="Отклонение",
        ["Baseline start"]="Базово начало",
        ["Baseline finish"]="Базов край",
        ["Apply"]="Приложи",
        ["Cancel"]="Отказ",
        ["None"]="Без текст",
        ["Left"]="Отляво",
        ["Right"]="Отдясно",
        ["Center"]="В центъра",
        ["Bar"]="Лента",
        ["Summary"]="Обобщение",
        ["Critical"]="Критична",
        ["Rounded"]="Заоблена",
        ["Square"]="Правоъгълна",
        ["Shape"]="Форма",
        ["Show links"]="Покажи връзки",
        ["Show baseline"]="Покажи базов план",
        ["Weekends"]="Неработни дни",
        ["Grid lines"]="Мрежа",
        ["Bar height"]="Височина на лентата",
        ["Row height"]="Височина на реда",
        ["Monday"]="Понеделник",
        ["Tuesday"]="Вторник",
        ["Wednesday"]="Сряда",
        ["Thursday"]="Четвъртък",
        ["Friday"]="Петък",
        ["Saturday"]="Събота",
        ["Sunday"]="Неделя",
        ["Project files"]="Файлове на проекти",
        ["Dependencies"]="Зависимости",
        ["Link"]="Свържи",
        ["Unlink"]="Премахни връзки",
        ["Default"]="По подразбиране",
        ["Move up"]="Нагоре",
        ["Move down"]="Надолу",
        ["Previous versions"]="Предишни версии",
        ["About"]="За програмата",
        ["Gantt Chart"]="Диаграма на Гант",
        ["Open project"]="Отвори проект",
        ["Try sample"]="Примерен проект",
        ["Start your schedule"]="Създайте график",
        ["Add your first task or open an existing project."]="Добавете първата задача или отворете проект.",
        ["＋ Add task"]="＋ Добави задача",
        ["Insert above"]="Вмъкни отгоре",
        ["Find"]="Търси",
        ["Close"]="Затвори",
        ["Above"]="Над лентата",
        ["Below"]="Под лентата",
        ["Today"]="Днес",
        ["Set snapshot"]="Запиши план",
        ["Tracking"]="Отчитане",
        ["Deadline"]="Краен срок",
        ["Deadline variance"]="Отклонение от срока",
        ["Fixed cost"]="Фиксиран разход",
        ["Actual start"]="Реално начало",
        ["Actual finish"]="Реален край",
        ["Remaining"]="Остават дни",
        ["Expected"]="По план (%)",
        ["Successors"]="Следващи",
        ["Free slack"]="Свободен резерв",
        ["Late start"]="Късно начало",
        ["Late finish"]="Късен край",
        ["Start variance"]="Откл. начало",
        ["Behind"]="Изостава",
        ["Not started"]="Не е започната",
        ["On track"]="По график",
        ["Missed deadline"]="Пропуснат срок",
        ["No predecessors"]="Без предшественици",
        ["No successors"]="Без следващи задачи",
        ["No dependencies"]="Без връзки",
        ["Recurring"]="Повторения",
        ["Task calendar"]="Календар на задача",
        ["Split"]="Прекъсване",
        ["As of"]="Към дата",
        ["Status date"]="Дата на отчета",
        ["Settings"]="Настройки",
        ["Project finish"]="Край на проекта",
        ["Critical threshold"]="Критичен резерв",
        ["Compare"]="Сравни",
        ["Compare baselines"]="Сравни планове",
        ["Baseline slot"]="Базов план №",
        ["Statistics"]="Статистика",
        ["Reports"]="Отчети",
        ["Formula"]="Формула",
        ["Indicator"]="Индикатор",
        ["Task indicators"]="Знаци за задачата",
        ["With notes"]="С бележки",
        ["Constrained tasks"]="С ограничения",
        ["Split tasks"]="С прекъсвания",
        ["With deadlines"]="С крайни срокове",
        ["Has issues"]="Със забележки от проверката",
        ["Expression"]="Израз",
        ["Lower threshold"]="Долна граница",
        ["Upper threshold"]="Горна граница",
        ["Show columns"]="Покажи колоните",
        ["Earned value"]="Усвоена стойност",
        ["Actual cost"]="Реален разход",
        ["Planned value"]="Планирана стойност",
        ["Budget"]="Бюджет",
        ["Forecast"]="Прогноза",
        ["Totals"]="Общо",
        ["Design report"]="Настрой отчет",
        ["My report"]="Моят отчет",
        ["Export CSV"]="Износ в CSV",
        ["Report title"]="Заглавие",
        ["Visible rows"]="Видими редове",
        ["Hide summaries"]="Скрий обобщенията",
        ["Subprojects"]="Подпроекти",
        ["Link project"]="Свържи проект",
        ["Refresh source"]="Опресни от файл",
        ["Detach"]="Отдели",
        ["Source"]="Източник",
        ["Working time"]="Работно време",
        ["Hours"]="Часове",
        ["Shift start"]="Начало на смяна",
        ["Shift hours"]="Часове на смяна",
        ["Start time"]="Начален час",
        ["Finish time"]="Краен час",
        ["Elapsed"]="Без прекъсване",
        ["Check project"]="Провери проекта",
        ["Automation"]="Автоматизация",
        ["Issues"]="Забележки",
        ["Hourly"]="По часове",
        ["Hourly scheduling"]="Почасово планиране",
        ["Slack hours"]="Резерв в часове",
        ["Delayed"]="Закъсняващи",
        ["Start variance (h)"]="Откл. начало (ч)",
        ["Finish variance (h)"]="Откл. край (ч)",
        ["Free hours"]="Свободни часове",
        ["Middle tier"]="Среден ред",
        ["Days per column"]="Дни в колона",
        ["Week"]="Седмица",
        ["Quarter"]="Тримесечие",
        ["Project information"]="Данни за проекта",
        ["Project title"]="Име на проекта",
        ["Manager"]="Ръководител",
        ["Current date"]="Текуща дата",
        ["Schedule from"]="Планиране от",
        ["Priority"]="Приоритет",
        ["BG holidays"]="БГ празници",
        ["Calendar days"]="Календарни дни",
        ["Working days"]="Работни дни",
        ["Project default"]="Според проекта",
        ["Count days"]="Броене на дните",
        ["Mon–Fri"]="Пон – Пет",
        ["Mon–Sat"]="Пон – Съб",
        ["Every day"]="Всеки ден",
        ["Custom"]="По избор",
        ["Network"]="Мрежа от задачи",
        ["Month"]="Месец",
        ["Details"]="Детайли",
        ["Update tasks"]="Обнови задачи",
        ["Schedule table"]="Срокове",
        ["Deadline table"]="Крайни срокове",
        ["Tracking table"]="Изпълнение",
        ["Cost table"]="Разходи",
        ["Tables"]="Таблици",
        ["Copy project"]="Копие на проект",
        ["Save template"]="Запиши шаблон",
        ["From template"]="От шаблон",
        ["Every"]="Интервал",
        ["Occurrences"]="Повторения",
        ["Yearly"]="Годишно",
        ["Group by"]="Групиране по",
        ["Progress line"]="Отчетна линия",
        ["Planned"]="Планирано",
        ["Report"]="Отчет",
        ["Planned start"]="Планирано начало",
        ["Planned finish"]="Планиран край",
        ["Project options"]="Настройки на проекта",
        ["Calendar view"]="Месечен изглед",
        ["Schedule from finish"]="Планиране от края",
        ["Months"]="Месеци",
        ["Unfinished"]="Незавършени",
        ["Reschedule"]="Премести остатъка",
        ["Milestones"]="Етапи",
        ["Project template"]="Шаблон за проект",
        ["Baseline cost"]="Базов разход",
        ["Cost variance"]="Откл. разход",
        ["Tracking Gantt"]="Гант с базов план",
        ["Today line"]="Линия за днес",
    };
    public static string Tr(string s)=>Bg?Texts.GetValueOrDefault(s,s):s;
}
public static class Fields
{
    public static readonly string[] All=["Name","Days","Start","Finish","Progress","Links","WBS","Slack","Baseline start","Baseline finish","Variance","Notes","Constraint","Constraint date","Deadline","Deadline variance","Status","Expected","Fixed cost","Actual start","Actual finish","Remaining","Successors","Free slack","Late start","Late finish","Start variance","Baseline cost","Cost variance","Actual cost","Start variance (h)","Finish variance (h)","Slack hours","Free hours","Source","Hours","Start time","Finish time","Elapsed","Formula","Indicator","Task indicators",..Rules.Extra];
    public static List<(string Key,int Width)> Parse(string text)
    {
        var list=new List<(string Key,int Width)>();
        foreach(var item in text.Split(','))
        {
            var a=item.Split(':');
            if(a.Length!=2||!All.Contains(a[0])||list.Any(x=>x.Key==a[0])||!int.TryParse(a[1],out var width)||width is <36 or >600)
                throw new FormatException(L.T("Widths must be between 36 and 600.","Ширината трябва да е от 36 до 600."));
            list.Add((a[0],width));
        }
        if(!list.Any(x=>x.Key=="Name"))throw new FormatException(L.T("Task name is required.","Колоната Задача е задължителна."));
        return list;
    }
}
public class Form:Window
{
    readonly StackPanel body=new(){Margin=new Thickness(18,10,18,14)};
    public Form(Window owner,string title)
    {
        SetResourceReference(BackgroundProperty,"Surface");
        SetResourceReference(ForegroundProperty,"Ink");
        Owner=owner;Title=L.Tr(title);Width=490;SizeToContent=SizeToContent.Height;MaxHeight=SystemParameters.WorkArea.Height*.94;
        WindowStartupLocation=WindowStartupLocation.CenterOwner;Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    public void Add(UIElement el)=>body.Children.Add(el);
    public void Hint(string text)=>body.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6),Foreground=Palette.Dark?Palette.BrushOf("#B6C7DC"):System.Windows.Media.Brushes.SlateGray});
    public T Field<T>(string label,T input) where T:Control
    {
        if(Palette.Dark&&input is TextBox or ComboBox or DatePicker){
            input.SetResourceReference(BackgroundProperty,"Head");
            input.SetResourceReference(ForegroundProperty,"Ink");
            input.SetResourceReference(BorderBrushProperty,"DividerBrush");
        }
        var line=new DockPanel{Margin=new Thickness(0,4,0,3)};
        line.Children.Add(new TextBlock{Text=L.Tr(label),Width=175,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center});
        if(input is DatePicker picker&&L.Bg)
        {
            picker.Language=System.Windows.Markup.XmlLanguage.GetLanguage("bg-BG");
            picker.Loaded+=(_,_)=>{
                var edit=MainWindow.Find<System.Windows.Controls.Primitives.DatePickerTextBox>(picker);
                if(edit?.Template.FindName("PART_Watermark",edit) is ContentControl mark)mark.Content="Изберете дата";
            };
        }
        input.Padding=new Thickness(5,4,5,4);line.Children.Add(input);body.Children.Add(line);return input;
    }
    public TextBox Text(string label,string value)=>Field(label,new TextBox{Text=value});
    public CheckBox Check(string label,bool value)=>Field(label,new CheckBox{IsChecked=value});
    public ComboBox Pick(string label,string value,string[] options)=>Field(label,new ComboBox{ItemsSource=options.Select(x=>new{Key=x,Name=Owner is MainWindow m&&Rules.Extra.Contains(x)?m.Header(x):L.Tr(x)}),DisplayMemberPath="Name",SelectedValuePath="Key",SelectedValue=value});
    public void Buttons(params (string Name,Action Action)[] items)
    {
        var line=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
        foreach(var item in items){var b=new Button{Content=L.Tr(item.Name)};b.Click+=(_,_)=>item.Action();line.Children.Add(b);}
        body.Children.Add(line);
    }
    public void ShowForm(Action apply)
    {
        var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Palette.Dark?System.Windows.Media.Brushes.LightSalmon:System.Windows.Media.Brushes.Firebrick};body.Children.Add(message);
        var cancel=new Button{Content=L.Tr("Cancel"),IsCancel=true};var ok=new Button{Content=L.Tr("Apply"),IsDefault=true};
        var line=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};
        line.Children.Add(cancel);line.Children.Add(ok);body.Children.Add(line);
        ok.Click+=(_,_)=>{try{apply();DialogResult=true;}catch(Exception ex){message.Text=ex.Message;}};
        ShowDialog();
    }
}
public partial class MainWindow
{
    void Styles(){var f=StylesForm(out var apply);f.ShowForm(apply);}
    internal Form StylesForm(out Action apply)
    {
        var s=Plan.Settings;var f=new Form(this,"Bar styles");
        string[] labels=["None","ID",..Fields.All];
        var left=f.Pick("Left",s.Left,labels);var mid=f.Pick("Center",s.Center,labels);var right=f.Pick("Right",s.Right,labels);
        var above=f.Pick("Above",s.Above,labels);var below=f.Pick("Below",s.Below,labels);
        f.Hint(L.T("Colours in #RRGGBB, e.g. #287DC4","Цветове в #RRGGBB, напр. #287DC4"));
        var bar=f.Text("Bar",s.Bar);var done=f.Text("Progress",s.Done);var critical=f.Text("Critical",s.CriticalColor);
        var summary=f.Text("Summary",s.Summary);var diamond=f.Text("Milestone",s.Diamond);var arrow=f.Text("Links",s.Arrow);
        var weekend=f.Text(L.T("Weekends and holidays","Уикенди и празници"),s.WeekendColour);
        var intensity=f.Text(L.T("Shade intensity (0–128)","Наситеност (0–128)"),s.ShadeAlpha.ToString());
        var shape=f.Pick("Shape",s.Shape,["Rounded","Square"]);
        string[] styles=["Full","Middle","Bottom","Hidden"];
        string[] names=[L.T("Full height","Пълна височина"),L.T("Middle line","Линия в средата"),L.T("Bottom line","Линия долу"),L.T("No fill","Без запълване")];
        var progressStyle=f.Pick(L.T("Progress fill","Запълване за напредък"),names[Array.IndexOf(styles,s.ProgressStyle)],names);
        string[] inks=["Auto","White","Black"];
        string[] inkNames=[L.Tr("Auto"),L.T("White","Бял"),L.T("Black","Черен")];
        var ink=f.Pick(L.T("Centre text colour","Цвят на текста в центъра"),inkNames[Array.IndexOf(inks,s.CenterInk)],inkNames);
        string[] symbols=[L.T("◆  Diamond","◆  Ромб"),L.T("●  Circle","●  Кръг"),L.T("■  Square","■  Квадрат")];
        string[] keys=["Diamond","Circle","Square"];
        var symbol=f.Pick(L.T("Milestone symbol","Символ за етап"),symbols[Array.IndexOf(keys,s.MilestoneShape)],symbols);
        string[] summaryKeys=["Bracket","Line","Rounded"];
        string[] summaryNames=[L.T("Bracket","Скоба"),L.T("Thin line","Тънка линия"),L.T("Rounded bar","Заоблена лента")];
        var summaryShape=f.Pick(L.T("Summary shape","Форма на обобщението"),summaryNames[Array.IndexOf(summaryKeys,s.SummaryShape)],summaryNames);
        var height=f.Text("Bar height",s.Height.ToString());var size=f.Text("Row height",s.RowSize.ToString());
        var links=f.Check("Show links",s.Links);var baseline=f.Check("Show baseline",s.Baseline);
        var shade=f.Check("Weekends",s.Shade);var grid=f.Check("Grid lines",s.Grid);var today=f.Check("Today line",s.Today);
        f.Hint(L.T("Bar 10–30 px. Row up to 80 px. Extra space for labels is added automatically.","Лента 10–30 px. Ред до 80 px. Пространството за надписи се добавя автоматично."));
        apply=()=>Configure(s with{SummaryShape=summaryKeys[summaryShape.SelectedIndex],MilestoneShape=keys[symbol.SelectedIndex],Left=(string)left.SelectedValue,Center=(string)mid.SelectedValue,Right=(string)right.SelectedValue,
            Above=(string)above.SelectedValue,Below=(string)below.SelectedValue,Bar=bar.Text.Trim(),Done=done.Text.Trim(),CriticalColor=critical.Text.Trim(),
            Summary=summary.Text.Trim(),Diamond=diamond.Text.Trim(),Arrow=arrow.Text.Trim(),Shape=(string)shape.SelectedValue,
            CenterInk=inks[ink.SelectedIndex],ProgressStyle=styles[progressStyle.SelectedIndex],WeekendColour=weekend.Text.Trim(),ShadeAlpha=int.Parse(intensity.Text),
            Height=int.Parse(height.Text),RowSize=Math.Max(int.Parse(size.Text),int.Parse(height.Text)+14),Links=links.IsChecked==true,
            Baseline=baseline.IsChecked==true,Shade=shade.IsChecked==true,Grid=grid.IsChecked==true,Today=today.IsChecked==true});
        return f;
    }
    void WorkCalendar()
    {
        var s=Plan.Settings;var f=new Form(this,"Calendar");
        string[] days=["Monday","Tuesday","Wednesday","Thursday","Friday","Saturday","Sunday"];
        var boxes=days.Select((d,i)=>f.Check(d,s.Week[i]=='1')).ToArray();
        f.Hint(L.T("Select working days. Enter excluded dates, separated by commas (yyyy-MM-dd).","Изберете работните дни. Въведете почивни дати със запетаи (ГГГГ-ММ-ДД)."));
        var dates=f.Text(L.T("Holidays","Празници"),string.Join(", ",s.Holidays.Select(d=>d.ToString("yyyy-MM-dd"))));
        dates.TextWrapping=TextWrapping.Wrap;
        f.ShowForm(()=>Configure(s with{Week=string.Concat(boxes.Select(b=>b.IsChecked==true?'1':'0')),
            Holidays=dates.Text.Split([',',';','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Select(x=>DateTime.ParseExact(x,"yyyy-MM-dd",CultureInfo.InvariantCulture)).Distinct().ToArray()}));
    }
    void Columns()
    {
        var f=new Form(this,"Columns");var list=Fields.Parse(Plan.Settings.Columns);
        var keys=list.Select(x=>x.Key).Concat(Fields.All.Except(list.Select(x=>x.Key))).ToList();
        var rows=keys.Select(k=>(Key:k,Use:new CheckBox{IsChecked=list.Any(x=>x.Key==k),IsEnabled=k!="Name",Content=Header(k),Width=158},
            Width:new TextBox{Text=(list.Any(x=>x.Key==k)?list.First(x=>x.Key==k).Width:92).ToString(),Width=55})).ToList();
        var panel=new StackPanel();
        void Draw()
        {
            foreach(StackPanel old in panel.Children)old.Children.Clear();panel.Children.Clear();
            for(int i=0;i<rows.Count;i++)
            {
                int pos=i;var item=rows[i];var line=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,4,0,4)};
                line.Children.Add(item.Use);line.Children.Add(item.Width);
                foreach(int dir in new[]{-1,1})
                {
                    var b=new Button{Content=dir<0?"↑":"↓",MinWidth=34,Padding=new Thickness(5,2,5,2),IsEnabled=i+dir>=0&&i+dir<rows.Count};
                    b.Click+=(_,_)=>{(rows[pos],rows[pos+dir])=(rows[pos+dir],rows[pos]);Draw();};
                    line.Children.Add(b);
                }
                panel.Children.Add(line);
            }
        }
        f.Hint(L.T("Visibility, width (36–600 px) and order. The first columns stay pinned while space allows.","Видимост, ширина (36–600 px) и ред. Първите колони остават фиксирани докато има място."));
        f.Add(panel);Draw();
        f.ShowForm(()=>Configure(Plan.Settings with{Columns=string.Join(",",rows.Where(x=>x.Use.IsChecked==true).Select(x=>x.Key+":"+x.Width.Text))}));
    }
}
