using System.Globalization;
using System.Windows;
using System.Windows.Controls;

internal sealed class ReadingPages
{
    readonly TextBlock measure = new();
    readonly Dictionary<int,int> previous = [];
    readonly Dictionary<int,int> next = [];
    string text = "";
    int[] boundaries = [0];
    double width, size;
    int lines, start;
    public int Offset => boundaries[start];
    public int Percent => text.Length == 0 ? 0 : (int)(100L * Offset / text.Length);
    string? visible;
    public string VisibleText => visible ??= Slice(start, End());

    public void Load(string value, int offset)
    {
        text = value;
        boundaries = [..StringInfo.ParseCombiningCharacters(text), text.Length];
        start = Array.BinarySearch(boundaries, Math.Clamp(offset, 0, Math.Max(0, text.Length - 1)));
        if (start < 0) start = Math.Max(0, ~start - 1);
        previous.Clear(); next.Clear(); visible = null;
    }

    public void Layout(TextBlock body, double available, int count)
    {
        available = Math.Max(1, available - body.Margin.Left - body.Margin.Right);
        if (available == width && size == body.FontSize && count == lines) return;
        width = available; size = body.FontSize; lines = count;
        measure.FontFamily = body.FontFamily; measure.FontSize = size; measure.FontWeight = body.FontWeight;
        measure.Language = body.Language; measure.LineHeight = body.LineHeight;
        measure.LineStackingStrategy = body.LineStackingStrategy; measure.TextWrapping = body.TextWrapping;
        previous.Clear(); next.Clear(); visible = null;
    }

    string Slice(int first, int last) => text[boundaries[first]..boundaries[last]].TrimEnd('\r','\n');
    bool Fits(int first, int last)
    {
        measure.Text = Slice(first, last);
        measure.Measure(new Size(width, double.PositiveInfinity));
        return measure.DesiredSize.Height <= measure.LineHeight * lines + 0.01;
    }

    // Exponential probing keeps the cost proportional to one screenful, even in long chapters.
    int CountFitting(int limit, Func<int,bool> fits)
    {
        if (limit <= 1) return limit;
        int low = 1, high = 2;
        while (high < limit && fits(high)) { low = high; high = Math.Min(limit, high * 2); }
        while (low < high) {
            int mid = (low + high + 1) / 2;
            if (fits(mid)) low = mid; else high = mid - 1;
        }
        return low;
    }

    int End()
    {
        if (!next.TryGetValue(start, out var end)) {
            end = start + CountFitting(boundaries.Length - start - 1, n => Fits(start, start + n));
            next[start] = end;
        }
        return end;
    }
    public void LastPage()
    {
        visible = null;
        var end = boundaries.Length - 1;
        start = end - CountFitting(end, n => Fits(end - n, end));
    }

    public bool Move(int direction)
    {
        if (direction > 0) {
            int end = End();
            if (end >= boundaries.Length - 1) return false;
            previous[end] = start; start = end;
        } else {
            if (start == 0) return false;
            if (!previous.TryGetValue(start, out var begin))
                begin = start - CountFitting(start, n => Fits(start - n, start));
            next[begin] = start; start = begin;
        }
        visible = null;
        return true;
    }
}
