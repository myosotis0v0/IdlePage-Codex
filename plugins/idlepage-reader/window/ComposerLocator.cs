using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

// Accessed serially on a worker thread. UI Automation can block while Chromium
// rebuilds the accessibility tree, so never query it on the overlay dispatcher.
internal sealed class ComposerLocator
{
    nint cachedHost;
    AutomationElement? frame;

    internal Rect? Locate(nint host)
    {
        try
        {
            if (host == cachedHost && frame is not null && Bounds(frame) is Rect cached)
                return cached;
            frame = null;
            cachedHost = host;
            var root = AutomationElement.FromHandle(host);
            var edits = root.FindAll(TreeScope.Descendants, new PropertyCondition(
                AutomationElement.ControlTypeProperty, ControlType.Edit));
            foreach (AutomationElement edit in edits)
            {
                if (!edit.Current.ClassName.Split(' ').Contains("ProseMirror") || Bounds(edit) is null)
                    continue;
                var node = edit;
                for (int i = 0; i < 6; i++)
                {
                    node = TreeWalker.RawViewWalker.GetParent(node);
                    if (node is null) break;
                    if (node.Current.ClassName.Contains("ComposerLayoutBody", StringComparison.Ordinal) &&
                        Bounds(node) is Rect rect)
                    {
                        frame = node;
                        return rect;
                    }
                }
            }
        }
        catch (Exception e) when (e is ElementNotAvailableException or COMException or InvalidOperationException or ArgumentException)
        {
            frame = null;
        }
        return null;
    }

    static Rect? Bounds(AutomationElement element)
    {
        var current = element.Current;
        if (current.IsOffscreen) return null;
        var rect = current.BoundingRectangle;
        return rect.Width > 0 && rect.Height > 0 && double.IsFinite(rect.Right) && double.IsFinite(rect.Bottom)
            ? rect : null;
    }
}
