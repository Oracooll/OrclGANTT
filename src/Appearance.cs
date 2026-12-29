using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace OrclGANTT;

internal enum Appearance { System, Light, Dark }

internal static class Palette
{
    static readonly string FileName=Path.Combine(L.Home,"theme.txt");
    internal static Appearance Mode {get;private set;}=Appearance.System;
    internal static bool Dark {get;private set;}
    internal static bool NeedsRefresh=>Mode==Appearance.System&&WindowsDark()!=Dark;
    internal static Appearance Load(string file)
    {
        try{
            if(File.Exists(file)&&Enum.TryParse<Appearance>(File.ReadAllText(file).Trim(),out var value)&&Enum.IsDefined(value))return value;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        return Appearance.System;
    }
    internal static bool IsDark(Appearance mode,bool windowsDark)=>mode==Appearance.Dark||mode==Appearance.System&&windowsDark;
    static bool WindowsDark()
    {
        try{return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Security.SecurityException){return false;}
    }
    internal static void Start()=>Apply(Load(FileName));
    internal static Brush BrushOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    internal static Brush Readable(string hex){
        var brush=(SolidColorBrush)BrushOf(hex);
        if(Dark&&hex=="#183350")return (Brush)Application.Current.FindResource("Ink");
        if(!Dark||Strip.CentreText("Auto",brush)==Brushes.Black)return brush;
        var c=brush.Color;
        return new SolidColorBrush(Color.FromRgb((byte)(125+c.R/2),(byte)(125+c.G/2),(byte)(125+c.B/2)));
    }
    internal static void Apply(Appearance mode,bool save=false)
    {
        if(save){Directory.CreateDirectory(L.Home);File.WriteAllText(FileName,mode.ToString());}
        Mode=mode;
        Dark=IsDark(mode,mode==Appearance.System&&WindowsDark());
        var app=Application.Current;
#pragma warning disable WPF0001
        app.ThemeMode=Dark?ThemeMode.Dark:ThemeMode.None;
#pragma warning restore WPF0001
        var r=app.Resources;
        void Set(string key,string day,string night)=>r[key]=BrushOf(Dark?night:day);
        r["TextColor"]=((SolidColorBrush)BrushOf(Dark?"#E2ECF6":"#183350")).Color;
        r["SelectColor"]=((SolidColorBrush)BrushOf(Dark?"#23537A":"#CBE6FF")).Color;
        Set("Ink","#183350","#E2ECF6");Set("Surface","#FFFFFF","#18222E");
        Set("Stripe","#F8FAFC","#1D2936");Set("Head","#EAF1F8","#263748");
        Set("Rule","#CBD6E1","#3A4C60");Set("Hover","#DFEBF6","#354E67");
        Set("DividerBrush","#97ADBE","#58748B");
    }
}

public partial class MainWindow
{
    void AttachChrome()
    {
        StateChanged+=(_,_)=>UpdateChrome();
        SourceInitialized+=(_,_)=>UpdateChrome();
        SystemEvents.UserPreferenceChanged+=PreferencesChanged;
        Closed+=(_,_)=>SystemEvents.UserPreferenceChanged-=PreferencesChanged;
        CloseButton.Resources["Hover"]=Brushes.Firebrick;
        SizeChanged+=(_,_)=>AdaptCommands();
        foreach(TabItem tab in Tools.Items){
            var scroll=(ScrollViewer)tab.Content;
            scroll.ScrollChanged+=(_,_)=>ClipCommands(scroll);
            scroll.Loaded+=(_,_)=>ClipCommands(scroll);
        }
        Tools.PreviewMouseLeftButtonDown+=(_,e)=>{
            if(Ancestor<TabItem>(e.OriginalSource as DependencyObject)==null)return;
            if(e.ClickCount==2||Tools.Height==36)ToggleRibbon();
        };
        Tools.PreviewMouseWheel+=(_,e)=>{
            if(Tools.SelectedContent is ScrollViewer scroll&&scroll.ScrollableWidth>0){
                scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset-Math.Sign(e.Delta)*120);e.Handled=true;
            }
        };
    }
    static IEnumerable<Button> CommandsIn(StackPanel groups)=>groups.Children.OfType<Border>()
        .Select(b=>b.Child).OfType<StackPanel>().SelectMany(g=>g.Children.OfType<Button>());
    internal void AdaptCommands()
    {
        foreach(var b in CommandsIn(Tasks))
            foreach(var text in ((StackPanel)b.Content).Children.OfType<TextBlock>())
                if(text.Tag is int threshold)text.Visibility=ActualWidth>=threshold?Visibility.Visible:Visibility.Collapsed;
    }
    static void ClipCommands(ScrollViewer view)
    {
        if(view.Content is not StackPanel groups||!view.IsVisible)return;
        foreach(var b in CommandsIn(groups)){
            if(!view.IsAncestorOf(b))continue;
            double x=b.TranslatePoint(new Point(),view).X;
            bool fits=x>=-1&&x+b.ActualWidth<=view.ActualWidth+1;
            b.Opacity=fits?1:0;b.IsHitTestVisible=fits;b.IsTabStop=fits;
        }
    }
    void PreferencesChanged(object sender,UserPreferenceChangedEventArgs args)
    {
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(new Action(()=>{
            if(IsLoaded&&Palette.NeedsRefresh)Run(()=>ChangeTheme(Appearance.System,false));
        }));
    }
    void UpdateChrome()
    {
        bool max=WindowState==WindowState.Maximized;
        Frame.Margin=max?SystemParameters.WindowResizeBorderThickness:new Thickness(0);
        MaxButton.Content=max?"\uE923":"\uE922";
        MaxButton.ToolTip=max?L.T("Restore","Възстанови"):L.T("Maximize","Увеличи");
        MinButton.ToolTip=L.T("Minimize","Минимизирай");CloseButton.ToolTip=L.Tr("Close");
        ThemeButton.ToolTip=L.T("Theme","Тема")+" · "+ThemeName(Palette.Mode);
        ThemeLabel.Text=ThemeName(Palette.Mode);
        ThemeGlyph.Text=Palette.Mode switch{Appearance.Light=>"\uE706",Appearance.Dark=>"\uE708",_=>"\uE770"};
        Application.Current.Resources["MoreLabel"]=L.T("All commands in this tab","Всички команди в раздела");
        foreach(var b in new[]{ThemeButton,MaxButton,MinButton,CloseButton})
            System.Windows.Automation.AutomationProperties.SetName(b,b.ToolTip.ToString());
    }
    void MaximizeClick(object sender,RoutedEventArgs e){
        if(WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(this);else SystemCommands.MaximizeWindow(this);
    }
    void MinimizeClick(object sender,RoutedEventArgs e)=>SystemCommands.MinimizeWindow(this);
    void CloseClick(object sender,RoutedEventArgs e)=>Close();
    void LessZoom(object sender,RoutedEventArgs e)=>Run(()=>WheelZoom(-1,Chart.ActualWidth/2));
    void MoreZoom(object sender,RoutedEventArgs e)=>Run(()=>WheelZoom(1,Chart.ActualWidth/2));
    bool updatingZoom;
    void ShowZoom(int zoom)
    {
        updatingZoom=true;
        try{
            ZoomSlider.Maximum=Levels.Length-1;
            ZoomSlider.Value=Enumerable.Range(0,Levels.Length).MinBy(i=>Math.Abs(Levels[i]-zoom));
            ZoomLabel.Text=Math.Round(zoom*100d/28)+"%";
            ZoomSlider.ToolTip=ZoomLabel.Text;
        }finally{updatingZoom=false;}
    }
    void SliderChanged(object sender,RoutedPropertyChangedEventArgs<double> e)
    {
        if(updatingZoom||!IsLoaded)return;
        int next=Levels[(int)Math.Round(e.NewValue)];
        Run(()=>{
            var scroll=Find<ScrollViewer>(Chart)!;
            double x=scroll.ViewportWidth/2;
            ApplyZoom(next,Math.Max(0,(scroll.HorizontalOffset+x)*next/Plan.Settings.Zoom-x));
        });
    }
    static string ThemeName(Appearance mode)=>mode switch{
        Appearance.Light=>L.T("Light","Светла"),Appearance.Dark=>L.T("Dark","Тъмна"),_=>L.T("System","Система")};
    internal ContextMenu ThemeMenu()
    {
        var menu=new ContextMenu{PlacementTarget=ThemeButton,Placement=PlacementMode.Bottom};
        foreach(var mode in new[]{Appearance.Light,Appearance.Dark,Appearance.System}){
            var item=new MenuItem{Header=ThemeName(mode),IsCheckable=true,IsChecked=Palette.Mode==mode};
            item.Click+=(_,_)=>Run(()=>ChangeTheme(mode,true));menu.Items.Add(item);
        }
        return menu;
    }
    void ChooseTheme(object sender,RoutedEventArgs e)=>ThemeMenu().IsOpen=true;
    internal void ChangeTheme(Appearance mode,bool save)
    {
        UpdateLayout();
        var selected=Table.SelectedItems.Cast<Row>().ToArray();
        int index=Index;
        var left=Find<ScrollViewer>(Table);var right=Find<ScrollViewer>(Chart);
        var x=left?.HorizontalOffset??0;var y=left?.VerticalOffset??0;var t=right?.HorizontalOffset??0;
        Palette.Apply(mode,save);UpdateChrome();UpdateLayout();
        columnKey="";Refresh(index);
        if(selected.Length>0){
            selectingChain=true;
            try{
                Table.SelectedItems.Clear();
                var existing=Table.Items.Cast<Row>().ToHashSet();
                foreach(var row in selected)if(existing.Contains(row))Table.SelectedItems.Add(row);
            }finally{selectingChain=false;Enable();SelectionTip();}
        }
        UpdateLayout();
        left=Find<ScrollViewer>(Table);right=Find<ScrollViewer>(Chart);
        left?.ScrollToHorizontalOffset(x);right?.ScrollToHorizontalOffset(t);
        left?.ScrollToVerticalOffset(y);right?.ScrollToVerticalOffset(y);UpdateLayout();
    }
    internal void ToggleRibbon()=>Tools.Height=Tools.Height==36?74:36;
    internal ContextMenu CommandsMenu()
    {
        var menu=new ContextMenu();
        if(Tools.SelectedContent is ScrollViewer{Content:StackPanel groups})
            foreach(var group in groups.Children.OfType<Border>()){
                if(group.Child is not StackPanel line)continue;
                if(menu.Items.Count>0)menu.Items.Add(new Separator());
                foreach(var button in line.Children.OfType<Button>()){
                    var item=new MenuItem{Header=button.ToolTip,IsEnabled=button.IsEnabled};
                    item.Click+=(_,_)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    menu.Items.Add(item);
                }
            }
        menu.Items.Add(new Separator());
        var collapse=new MenuItem{Header=L.T("Collapse ribbon","Свий лентата"),InputGestureText="Ctrl+F1"};
        collapse.Click+=(_,_)=>ToggleRibbon();menu.Items.Add(collapse);return menu;
    }
    void OverflowClick(object sender,RoutedEventArgs e)
    {
        var menu=CommandsMenu();menu.PlacementTarget=(Button)sender;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
}
