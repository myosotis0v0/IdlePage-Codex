using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

internal sealed record PanelRow(string Label, string Search, Book? Book = null, Chapter? Chapter = null, bool Resume = false, string Detail = "")
{
    public bool Selectable => Book != null || Chapter != null;
    public string Description => Detail.Length == 0 ? Label : $"{Label} · {Detail}";
}

internal partial class ReaderPanel : Window
{
    readonly ReaderWindow reader;
    readonly Options original;
    readonly List<PanelRow> entries = [];
    readonly List<Slider> sliders = [];
    Book? browsing;
    bool committed;
    string? selectedBook;
    internal nint Handle => new WindowInteropHelper(this).Handle;

    internal ReaderPanel(ReaderWindow reader)
    {
        this.reader = reader; original = reader.Settings;
        InitializeComponent();
        FontWeight = reader.ReaderWeight;
        Owner = reader;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Closed += (_, _) => { if (!committed && editing) reader.ApplyStyle(original); };
        Deactivated += (_, _) => { if (IsVisible) Close(); };
        PreviewKeyDown += (_, e) => {
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
            else if (e.Key == Key.Enter && BrowsePane.IsVisible && Rows.SelectedItem is PanelRow row) {
                Choose(row); e.Handled = true;
            } else if (e.Key == Key.Down && Search.IsKeyboardFocused && Rows.Items.Count > 0) {
                if (Rows.SelectedItem != null && Rows.ItemContainerGenerator.ContainerFromItem(Rows.SelectedItem) is ListBoxItem item)
                    item.Focus();
                e.Handled = true;
            }
        };
        Width = 168;
    }

    bool editing;
    void Browse(Book? book)
    {
        browsing = book;
        MenuPane.Visibility = StylePane.Visibility = Visibility.Collapsed;
        BrowsePane.Visibility = Visibility.Visible; Width = 360;
        Heading.Text = book?.Title ?? "书架";
        Hint.Text = book == null ? "搜索书名" : "搜索章节、序号或卷名";
        System.Windows.Automation.AutomationProperties.SetName(Search, Hint.Text);
        entries.Clear(); selectedBook = null;
        if (book == null) {
            selectedBook = reader.CurrentBook.Id;
            foreach (var item in reader.Library.Books()) {
                var mark = reader.FindBookmark(item.Id);
                entries.Add(new(item.Title, item.Title, Book: item, Detail: mark?.Title ?? ""));
            }
        } else {
            var chapters = reader.Library.Catalog(book.Id);
            var mark = reader.FindBookmark(book.Id);
            if (mark != null && chapters.FirstOrDefault(c => c.Id == mark.ChapterId) is {} resume)
                entries.Add(new($"继续阅读 · {resume.Title}", resume.Title, Chapter:resume, Resume:true, Detail:$"{mark.Percent}%"));
            string? volume = null;
            for (int i = 0; i < chapters.Length; i++) {
                var c = chapters[i];
                if (volume != c.Volume && c.Volume.Length > 0) entries.Add(new(c.Volume,c.Volume));
                volume = c.Volume;
                var detail = book.Id == reader.CurrentBook.Id && c.Id == reader.CurrentChapter.Id ? "当前章" : "";
                entries.Add(new(c.Title, $"{i+1} {c.Title} {volume}", Chapter:c, Detail:detail));
            }
        }
        Search.Clear(); Filter(); Search.Focus(); reader.PositionPanel();
    }

    void Filter()
    {
        var query = Search.Text.Trim();
        var visible = entries.Where(r => r.Resume || r.Search.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        Rows.ItemsSource = visible;
        Rows.SelectedItem = visible.FirstOrDefault(r => selectedBook != null && r.Book?.Id == selectedBook)
            ?? visible.FirstOrDefault(r => r.Book != null || r.Chapter != null);
        if (Rows.SelectedItem != null) Rows.ScrollIntoView(Rows.SelectedItem);
        Notify(visible.Count != 0 ? "" : entries.Count == 0 ? "本机还没有这本书的目录缓存。" : "没有匹配项");
    }
    void Notify(string text) { Notice.Text = text; Notice.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible; }
    void FilterChanged(object sender, TextChangedEventArgs e) => Filter();
    void ShelfClick(object sender, RoutedEventArgs e) => Browse(null);
    void CatalogClick(object sender, RoutedEventArgs e) => Browse(reader.CurrentBook);
    void BackClick(object sender, RoutedEventArgs e)
    {
        if (browsing != null) Browse(null);
        else { BrowsePane.Visibility = Visibility.Collapsed; MenuPane.Visibility = Visibility.Visible; Width = 168; reader.PositionPanel(); }
    }
    void RowClicked(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(Rows, e.OriginalSource as DependencyObject) is ListBoxItem { Content: PanelRow row })
            Choose(row);
    }
    void Choose(PanelRow row)
    {
        if (row.Book != null) Browse(row.Book);
        else if (row.Chapter != null && browsing != null) {
            var offset = row.Resume ? reader.FindBookmark(browsing.Id)?.Offset ?? 0 : 0;
            if (reader.ReadChapter(browsing,row.Chapter,offset)) Close();
            else Notify("此章正文未缓存，可返回选择其他章节。");
        }
    }

    void StyleClick(object sender, RoutedEventArgs e)
    {
        MenuPane.Visibility = Visibility.Collapsed; StylePane.Visibility = Visibility.Visible;
        Width = 308;
        var o = reader.Settings;
        AddSlider("正文宽度",160,900,1,o.TextWidth," DIP");
        AddSlider("每页行数",1,6,1,o.Lines," 行");
        AddSlider("字号",10,24,1,o.FontSize," DIP");
        AddSlider("文字透明度",10,100,1,Math.Round(o.TextOpacity * 100),"%");
        editing = true; reader.PositionPanel();
    }
    void AddSlider(string name, double min, double max, double step, double value, string unit)
    {
        var header = new DockPanel();
        var readout = new TextBlock { Text = $"{value:0}{unit}", FontSize = 12,
            Foreground = (System.Windows.Media.Brush)FindResource("Accent") };
        DockPanel.SetDock(readout,Dock.Right);
        header.Children.Add(readout);
        header.Children.Add(new TextBlock { Text = name });
        var slider = new Slider { Minimum=min, Maximum=max, TickFrequency=step, IsSnapToTickEnabled=true, Value=value, Margin=new Thickness(0,1,0,6) };
        System.Windows.Automation.AutomationProperties.SetName(slider, name);
        slider.ValueChanged += (_,_) => {
            readout.Text = $"{slider.Value:0}{unit}";
            if (editing) reader.ApplyStyle(original with { TextWidth=sliders[0].Value, Lines=(int)sliders[1].Value,
                FontSize=sliders[2].Value, TextOpacity=sliders[3].Value/100 });
        };
        sliders.Add(slider); Controls.Children.Add(header); Controls.Children.Add(slider);
    }
    void DefaultClick(object sender, RoutedEventArgs e)
    {
        var d = new Options();
        sliders[0].Value=d.TextWidth; sliders[1].Value=d.Lines; sliders[2].Value=d.FontSize; sliders[3].Value=d.TextOpacity*100;
    }
    void CancelClick(object sender, RoutedEventArgs e) => Close();
    void SaveClick(object sender, RoutedEventArgs e) { if (reader.SaveStyle()) { committed=true; Close(); } }
}
