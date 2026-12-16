using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LasecFDT.Fdt1.Ui
{
    /// <summary>
    /// Legacy DTMs may treat the other decimal separator as a thousands separator
    /// (e.g. 2.5 becomes 25 under pt-BR). Adapt input to the format the DTM displays,
    /// before its own validation/conversion. Never change the Windows locale or HART bytes.
    /// </summary>
    internal sealed class NumericEditCompatibility : IMessageFilter, IDisposable
    {
        private readonly Control _root;
        private readonly Dictionary<IntPtr, DecimalEdit> _edits = new Dictionary<IntPtr, DecimalEdit>();
        private static readonly Regex DecimalDisplay = new Regex(@"^\s*[+-]?\d+([.,])\d+(?:[eE][+-]?\d+)?\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex DecimalInput = new Regex(@"^\s*[+-]?(?:\d+(?:[.,]\d*)?|[.,]\d+)(?:[eE][+-]?\d+)?\s*$", RegexOptions.CultureInvariant);

        internal NumericEditCompatibility(Control root)
        {
            _root = root;
            Application.AddMessageFilter(this);
        }

        internal static bool TryGetSeparator(string display, out char separator)
        {
            var match = DecimalDisplay.Match(display ?? "");
            separator = match.Success ? match.Groups[1].Value[0] : '\0';
            return match.Success;
        }

        internal static bool TryNormalizePaste(string text, char separator, out string normalized)
        {
            normalized = null;
            if ((separator != '.' && separator != ',') || !DecimalInput.IsMatch(text ?? "")) return false;
            normalized = text.Trim().Replace('.', separator).Replace(',', separator);
            return true;
        }

        public bool PreFilterMessage(ref Message m)
        {
            // Observe before a click/key changes the original formatted value. Pages are
            // created lazily by the DTM, so enumerating controls only at Open is insufficient.
            if (!_root.IsDisposed && _root.IsHandleCreated && m.HWnd != IntPtr.Zero &&
                IsChild(_root.Handle, m.HWnd) && !_edits.ContainsKey(m.HWnd))
            {
                var name = new StringBuilder(128);
                GetClassName(m.HWnd, name, name.Capacity);
                string cls = name.ToString();
                if (cls.Equals("Edit", StringComparison.OrdinalIgnoreCase) || cls.Equals("ThunderRT6TextBox", StringComparison.OrdinalIgnoreCase))
                {
                    // Do not touch password/read-only controls, combo boxes or ordinary
                    // text/identifier fields. A formatted decimal is required to opt in.
                    int style = GetWindowLong(m.HWnd, -16);
                    var value = new StringBuilder(256);
                    GetWindowText(m.HWnd, value, value.Capacity);
                    if ((style & (0x20 | 0x800)) == 0 && TryGetSeparator(value.ToString(), out char separator))
                    {
                        var hwnd = m.HWnd;
                        var edit = new DecimalEdit(hwnd, separator, () => _edits.Remove(hwnd));
                        _edits.Add(m.HWnd, edit);
                        Frame.DtmSession.Trace?.Invoke($"Decimal input: {cls}, separator '{separator}'");
                    }
                }
            }
            return false;
        }

        public void Dispose()
        {
            Application.RemoveMessageFilter(this);
            foreach (var edit in _edits.Values) edit.ReleaseHandle();
            _edits.Clear();
        }

        private sealed class DecimalEdit : NativeWindow
        {
            private readonly char _separator;
            private readonly Action _destroyed;
            internal DecimalEdit(IntPtr hwnd, char separator, Action destroyed)
            {
                _separator = separator;
                _destroyed = destroyed;
                AssignHandle(hwnd);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x0102 /* WM_CHAR */ && (m.WParam.ToInt64() == '.' || m.WParam.ToInt64() == ','))
                    m.WParam = new IntPtr(_separator);
                if (m.Msg == 0x0302 /* WM_PASTE */)
                {
                    try
                    {
                        if (TryNormalizePaste(Clipboard.GetText(), _separator, out string normalized))
                            SendMessage(Handle, 0x00C2 /* EM_REPLACESEL */, new IntPtr(1), normalized);
                    }
                    catch (ExternalException) { /* Clipboard busy: leave the value unchanged. */ }
                    // Invalid/ambiguous input must never silently become a different number.
                    m.Result = IntPtr.Zero;
                    return;
                }
                bool destroyed = m.Msg == 0x0082; // WM_NCDESTROY; HWNDs can be reused by another DTM page.
                base.WndProc(ref m);
                if (destroyed) _destroyed();
            }
        }

        [DllImport("user32.dll")] private static extern bool IsChild(IntPtr parent, IntPtr child);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wparam, string text);
    }
}
