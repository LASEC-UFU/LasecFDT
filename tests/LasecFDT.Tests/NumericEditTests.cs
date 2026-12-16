using System.Globalization;
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using LasecFDT.Fdt1.Comm;
using LasecFDT.Fdt1.Ui;
using Xunit;

namespace LasecFDT.Tests
{
    public class NumericEditTests
    {
        [Theory]
        [InlineData("0,00", '.', "2,5")]
        [InlineData("0,00", ',', "2,5")]
        [InlineData("0.00", ',', "2.5")]
        [InlineData("0.00", '.', "2.5")]
        [InlineData("FY-102", '.', "2.5")]
        [InlineData("123", '.', "2.5")]
        public void Native_edit_receives_the_displayed_decimal_separator(string initial, char input, string expected)
        {
            Sta.Run(() =>
            {
                using (var root = new Form())
                {
                    var hwnd = CreateWindowEx(0, "EDIT", initial, 0x50000000, 0, 0, 100, 24, root.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                    Assert.NotEqual(IntPtr.Zero, hwnd);
                    try
                    {
                        using (var compatibility = new NumericEditCompatibility(root))
                        {
                            var key = Message.Create(hwnd, 0x0100, new IntPtr('2'), IntPtr.Zero);
                            compatibility.PreFilterMessage(ref key);
                            SendMessage(hwnd, 0x00B1, IntPtr.Zero, new IntPtr(-1)); // select all
                            foreach (char c in new[] { '2', input, '5' }) SendMessage(hwnd, 0x0102, new IntPtr(c), IntPtr.Zero);
                            var actual = new StringBuilder(64);
                            GetWindowText(hwnd, actual, actual.Capacity);
                            Assert.Equal(expected, actual.ToString());
                        }
                    }
                    finally { DestroyWindow(hwnd); }
                }
            });
        }

        [Theory]
        [InlineData(1.5f)]
        [InlineData(2.5f)]
        public void Simulated_instrument_confirms_the_written_damping(float value)
        {
            var device = new HartDevice();
            var write = device.Execute(34, HartDevice.F(value));
            Assert.Equal((byte)0, write.ResponseCode);
            Assert.Equal(HartDevice.F(value), write.Data);
            Assert.Equal(value, device.Damping);
            var read = device.Execute(15, new byte[0]);
            Assert.Equal((byte)0, read.ResponseCode);
            Assert.Equal(17, read.Data.Length);
            Assert.Equal(HartDevice.F(value), new ArraySegment<byte>(read.Data, 11, 4));
            Assert.NotEqual((byte)0, device.Execute(34, HartDevice.F(float.NaN)).ResponseCode);
            Assert.Equal(value, device.Damping);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(int exStyle, string cls, string text, int style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
        [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
        [Theory]
        [InlineData("pt-BR", "2.5", ',', "2,5", 2.5)]
        [InlineData("pt-BR", "2,5", ',', "2,5", 2.5)]
        [InlineData("en-US", "2,5", '.', "2.5", 2.5)]
        [InlineData("en-US", "2.5", '.', "2.5", 2.5)]
        [InlineData("pt-BR", "-1.25e+2", ',', "-1,25e+2", -125)]
        public void Pasted_decimal_keeps_its_value_in_both_locales(string culture, string input, char separator, string expected, double value)
        {
            Assert.True(NumericEditCompatibility.TryNormalizePaste(input, separator, out var result));
            Assert.Equal(expected, result);
            Assert.Equal(value, double.Parse(result, NumberStyles.Float, CultureInfo.GetCultureInfo(culture)));
        }

        [Theory]
        [InlineData("1,234.56")]
        [InlineData("1.234,56")]
        [InlineData("1,2,3")]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("FY-102")]
        [InlineData("")]
        public void Ambiguous_or_nonnumeric_paste_is_not_reinterpreted(string text)
        {
            Assert.False(NumericEditCompatibility.TryNormalizePaste(text, ',', out _));
        }

        [Theory]
        [InlineData("0,00", true, ',')]
        [InlineData("100.0000", true, '.')]
        [InlineData("-1,25E+02", true, ',')]
        [InlineData("FY-102", false, '\0')]
        [InlineData("123", false, '\0')]
        [InlineData("1.234,00", false, '\0')]
        public void Only_formatted_decimal_fields_opt_in(string display, bool numeric, char separator)
        {
            Assert.Equal(numeric, NumericEditCompatibility.TryGetSeparator(display, out var result));
            Assert.Equal(separator, result);
        }
    }
}
