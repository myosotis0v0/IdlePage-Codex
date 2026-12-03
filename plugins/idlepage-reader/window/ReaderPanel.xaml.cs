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

    internal ReaderPanel(ReaderWindow reader, nint host = 0)
    {
        this.reader = reader; original = reader.Settings;
        InitializeComponent();
        FontWeight = reader.ReaderWeight;
        OnlineMenu.Visibility = RefreshButton.Visibility = reader.Online != null ? Visibility.Visible : Visibility.Collapsed;
        reader.OnlineChanged += OnlineStatus;
        Closed += (_, _) => reader.OnlineChanged -= OnlineStatus;
        OnlineStatus();
        if (host != 0) new WindowInteropHelper(this).Owner = host;
        else Owner = reader;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Closed += (_, _) => { if (!committed && editing) reader.ApplyStyle(original); };
        Deactivated += (_, _) => Dispatcher.BeginInvoke(new Action(() => {
            if (IsVisible && !IsActive) Close();
        }));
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
        RefreshButton.Visibility = reader.Online != null && book != NovelLibrary.Sample ? Visibility.Visible : Visibility.Collapsed;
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
    async void ShelfClick(object sender, RoutedEventArgs e) {
        Browse(null);
        if (reader.Online != null && !reader.Library.HasShelf) await RefreshList(null);
    }
    async void CatalogClick(object sender, RoutedEventArgs e) {
        var book = reader.CurrentBook;
        Browse(book);
        if (reader.Online != null && entries.Count == 0) await RefreshList(book);
    }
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
    async void Choose(PanelRow row)
    {
        if (row.Book != null) {
            Browse(row.Book);
            if (reader.Online != null && entries.Count == 0) await RefreshList(row.Book);
        }
        else if (row.Chapter != null && browsing != null) {
            var offset = row.Resume ? reader.FindBookmark(browsing.Id)?.Offset ?? 0 : 0;
            if (reader.ReadChapter(browsing,row.Chapter,offset)) Close();
            else if (reader.Online != null) {
                if (await reader.FetchChapter(browsing,row.Chapter,offset) && IsVisible) Close();
            } else Notify("此章正文未缓存，可返回选择其他章节。");
        }
    }

    void OnlineStatus() {
        OnlineNote.Text = reader.OnlineMessage;
        OnlineNote.Visibility = OnlineNote.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
    void OnlineClick(object s, RoutedEventArgs e) {
        MenuPane.Visibility = Visibility.Collapsed; OnlinePane.Visibility = Visibility.Visible; Width=274;
    }
    void MenuClick(object s, RoutedEventArgs e) {
        OnlinePane.Visibility=Visibility.Collapsed; MenuPane.Visibility=Visibility.Visible; Width=168;
    }
    async Task RefreshList(Book? book, bool reset = false) {
        var result = await reader.Fetch(reset ? "reset" : book == null ? "shelf" : "catalog",book?.Id);
        if (result.Ok && IsVisible && BrowsePane.IsVisible && browsing == book) Browse(book);
    }
    async void RefreshClick(object s,RoutedEventArgs e) => await RefreshList(browsing);
    async void SyncShelf(object s,RoutedEventArgs e) {
        OnlinePane.Visibility=Visibility.Collapsed; Browse(null); await RefreshList(null);
    }
    async void ResetBrowser(object s,RoutedEventArgs e) {
        OnlinePane.Visibility=Visibility.Collapsed; Browse(null); await RefreshList(null,true);
    }
    async void SyncChapter(object s,RoutedEventArgs e) {
        if (reader.CurrentBook == NovelLibrary.Sample) { OnlineNote.Text="请选择在线书籍后重新获取。"; OnlineNote.Visibility=Visibility.Visible; return; }
        var offset=reader.FindBookmark(reader.CurrentBook.Id)?.Offset ?? 0;
        if (await reader.FetchChapter(reader.CurrentBook,reader.CurrentChapter,offset,true) && IsVisible) Close();
    }
    async void ShowBrowser(object s,RoutedEventArgs e) => await reader.BrowserCommand("show");
    async void HideBrowser(object s,RoutedEventArgs e) => await reader.BrowserCommand("hide");
    async void CancelOnline(object s,RoutedEventArgs e) => await reader.BrowserCommand("cancel");
    async void RetryPrefetch(object s,RoutedEventArgs e) => await reader.BrowserCommand("retry");
    async void SetupBrowser(object s,RoutedEventArgs e) {
        if (reader.Online == null) return;
        try { Clipboard.SetText(reader.Online.CompanionDirectory); }
        catch (System.Runtime.InteropServices.ExternalException) { /* Path is also shown in the menu. */ }
        await reader.BrowserCommand("setup");
    }

    void SettingsClick(object sender, RoutedEventArgs e)
    {
        MenuPane.Visibility = Visibility.Collapsed;
        SettingsPane.Visibility = Visibility.Visible;
        Width = 308;
        PrefetchCount.Maximum = Options.MaxPrefetchChapters;
        PrefetchCount.Value = reader.Settings.PrefetchChapters;
        reader.PositionPanel();
    }
    void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (reader.SavePrefetch((int)PrefetchCount.Value)) Close();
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
        editing = true; UpdateSample(o); reader.PositionPanel();
    }
    void UpdateSample(Options style)
    {
        StyleSample.Width = style.TextWidth - 28;
        StyleSample.FontSize = style.FontSize;
        StyleSample.LineHeight = style.FontSize * 1.5;
        StyleSample.MaxHeight = StyleSample.LineHeight * style.Lines;
        StyleSample.Opacity = style.TextOpacity;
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
            if (editing) {
                var style = original with { TextWidth=sliders[0].Value, Lines=(int)sliders[1].Value,
                    FontSize=sliders[2].Value, TextOpacity=sliders[3].Value/100 };
                reader.ApplyStyle(style); UpdateSample(style);
            }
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
