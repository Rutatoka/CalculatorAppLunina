using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace CalculatorApp
{
    public partial class Form1 : Form
    {
        private const int MaxDigits = 16;
        private const int LongTextThreshold = 12;
        private const string NumberFormatPattern = "0.############################";

        private readonly NumberFormatInfo _numberFormat = CultureInfo.CurrentCulture.NumberFormat;
        private readonly Label _expression = new Label();
        private readonly Label _display = new Label();
        private readonly ListBox _historyList = new ListBox();
        private readonly Font _bigFont = new Font("Segoe UI", 28f);
        private readonly Font _smallFont = new Font("Segoe UI", 16f);

        private decimal? _accumulator;
        private char? _pendingOperator;
        private bool _startNewEntry = true;
        private bool _hasError;
        private bool _darkTheme;

        private sealed class CalcButton : Button
        {
            public CalcButton()
            {
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
            }
        }

        private sealed class Palette
        {
            public Color Window { get; init; }
            public Color Button { get; init; }
            public Color Text { get; init; }
            public Color Display { get; init; }
            public Color Border { get; init; }
        }

        public Form1()
        {
            InitializeComponent();
            BuildUi();
            ApplyTheme();
            ResetState();
        }

        // ---------- Построение интерфейса ----------

        private void BuildUi()
        {
            Text = "Калькулятор";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 460);
            MinimumSize = new Size(560, 420);
            Font = new Font("Segoe UI", 10f);
            KeyPreview = true;
            KeyPress += OnFormKeyPress;

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(8)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            root.Controls.Add(BuildCalculatorPanel(), 0, 0);
            root.Controls.Add(BuildHistoryPanel(), 1, 0);
            Controls.Add(root);
        }

        private Control BuildCalculatorPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _expression.Dock = DockStyle.Fill;
            _expression.TextAlign = ContentAlignment.MiddleRight;
            _expression.AutoEllipsis = true;

            _display.Dock = DockStyle.Fill;
            _display.TextAlign = ContentAlignment.MiddleRight;
            _display.AutoEllipsis = true;
            _display.Padding = new Padding(0, 0, 6, 0);
            _display.Font = _bigFont;

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 5
            };
            for (int i = 0; i < 4; i++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            }
            for (int i = 0; i < 5; i++)
            {
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 20f));
            }

            grid.Controls.Add(CreateButton("C", OnClearClick), 0, 0);
            grid.Controls.Add(CreateButton("<-", OnBackspaceClick), 1, 0);
            grid.Controls.Add(CreateButton("+/-", OnNegateClick), 2, 0);
            grid.Controls.Add(CreateButton("/", OnOperatorClick), 3, 0);

            string[] digitLayout = { "7", "8", "9", "4", "5", "6", "1", "2", "3" };
            for (int i = 0; i < digitLayout.Length; i++)
            {
                grid.Controls.Add(CreateButton(digitLayout[i], OnDigitClick), i % 3, 1 + i / 3);
            }

            grid.Controls.Add(CreateButton("*", OnOperatorClick), 3, 1);
            grid.Controls.Add(CreateButton("-", OnOperatorClick), 3, 2);
            grid.Controls.Add(CreateButton("+", OnOperatorClick), 3, 3);

            CalcButton zeroButton = CreateButton("0", OnDigitClick);
            grid.Controls.Add(zeroButton, 0, 4);
            grid.SetColumnSpan(zeroButton, 2);

            grid.Controls.Add(CreateButton(_numberFormat.NumberDecimalSeparator, OnDecimalClick), 2, 4);
            grid.Controls.Add(CreateButton("=", OnEqualsClick), 3, 4);

            layout.Controls.Add(_expression, 0, 0);
            layout.Controls.Add(_display, 0, 1);
            layout.Controls.Add(grid, 0, 2);
            return layout;
        }

        private Control BuildHistoryPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(8, 0, 0, 0)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42f));

            var title = new Label
            {
                Text = "История",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _historyList.Dock = DockStyle.Fill;
            _historyList.BorderStyle = BorderStyle.FixedSingle;
            _historyList.IntegralHeight = false;
            _historyList.DoubleClick += OnHistoryDoubleClick;

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(_historyList, 0, 1);
            layout.Controls.Add(CreateButton("Сохранить", OnSaveClick, 11f), 0, 2);
            layout.Controls.Add(CreateButton("Загрузить", OnLoadClick, 11f), 0, 3);
            layout.Controls.Add(CreateButton("Сменить тему", OnThemeClick, 11f), 0, 4);
            return layout;
        }

        private CalcButton CreateButton(string text, EventHandler handler, float fontSize = 16f)
        {
            var button = new CalcButton
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = new Padding(3),
                Font = fontSize == 16f ? _smallFont : new Font("Segoe UI", fontSize)
            };
            button.Click += handler;
            return button;
        }

        // ---------- Обработчики кнопок ----------

        private void OnDigitClick(object? sender, EventArgs e)
        {
            if (sender is Button button && button.Text.Length > 0)
            {
                AppendDigit(button.Text[0]);
            }
        }

        private void OnOperatorClick(object? sender, EventArgs e)
        {
            if (sender is Button button && button.Text.Length > 0)
            {
                SetOperator(button.Text[0]);
            }
        }

        private void OnDecimalClick(object? sender, EventArgs e) => AppendDecimal();

        private void OnEqualsClick(object? sender, EventArgs e) => Calculate();

        private void OnClearClick(object? sender, EventArgs e) => ResetState();

        private void OnBackspaceClick(object? sender, EventArgs e) => Backspace();

        private void OnNegateClick(object? sender, EventArgs e) => Negate();

        private void OnThemeClick(object? sender, EventArgs e)
        {
            _darkTheme = !_darkTheme;
            ApplyTheme();
        }

        private void OnFormKeyPress(object? sender, KeyPressEventArgs e)
        {
            char c = e.KeyChar;

            if (c >= '0' && c <= '9')
            {
                AppendDigit(c);
            }
            else if (c == '+' || c == '-' || c == '*' || c == '/')
            {
                SetOperator(c);
            }
            else if (c == '=' || c == '\r')
            {
                Calculate();
            }
            else if (c == '\b')
            {
                Backspace();
            }
            else if (c == '.' || c == ',')
            {
                AppendDecimal();
            }
            else if (c == (char)27)
            {
                ResetState();
            }
            else
            {
                return;
            }

            e.Handled = true;
        }

        // ---------- Логика калькулятора ----------

        private void AppendDigit(char digit)
        {
            if (_hasError)
            {
                ResetState();
            }

            if (_startNewEntry)
            {
                SetDisplay(digit.ToString());
                _startNewEntry = false;
                return;
            }

            string current = _display.Text;
            if (CountDigits(current) >= MaxDigits)
            {
                return;
            }

            SetDisplay(current == "0" ? digit.ToString() : current + digit);
        }

        private void AppendDecimal()
        {
            if (_hasError)
            {
                ResetState();
            }

            string separator = _numberFormat.NumberDecimalSeparator;

            if (_startNewEntry)
            {
                SetDisplay("0" + separator);
                _startNewEntry = false;
                return;
            }

            if (!_display.Text.Contains(separator, StringComparison.Ordinal))
            {
                SetDisplay(_display.Text + separator);
            }
        }

        private void SetOperator(char op)
        {
            if (_hasError)
            {
                return;
            }

            if (!TryReadDisplay(out decimal current))
            {
                ShowError("Некорректный ввод");
                return;
            }

            if (_pendingOperator.HasValue && _accumulator.HasValue && !_startNewEntry)
            {
                decimal left = _accumulator.Value;
                if (!TryCalculate(left, _pendingOperator.Value, current, out decimal result))
                {
                    return;
                }

                AddHistory(left, _pendingOperator.Value, current, result);
                _accumulator = result;
                SetDisplay(Format(result));
            }
            else if (!_pendingOperator.HasValue)
            {
                _accumulator = current;
            }

            _pendingOperator = op;
            _startNewEntry = true;
            _expression.Text = Format(_accumulator.GetValueOrDefault()) + " " + op;
        }

        private void Calculate()
        {
            if (_hasError)
            {
                return;
            }

            if (!_pendingOperator.HasValue || !_accumulator.HasValue)
            {
                _startNewEntry = true;
                return;
            }

            decimal left = _accumulator.Value;
            decimal right = left;

            if (!_startNewEntry && !TryReadDisplay(out right))
            {
                ShowError("Некорректный ввод");
                return;
            }

            char op = _pendingOperator.Value;
            if (!TryCalculate(left, op, right, out decimal result))
            {
                return;
            }

            AddHistory(left, op, right, result);
            _expression.Text = Format(left) + " " + op + " " + Format(right) + " =";
            SetDisplay(Format(result));

            _accumulator = null;
            _pendingOperator = null;
            _startNewEntry = true;
        }

        private bool TryCalculate(decimal left, char op, decimal right, out decimal result)
        {
            result = 0m;

            try
            {
                switch (op)
                {
                    case '+':
                        result = left + right;
                        break;
                    case '-':
                        result = left - right;
                        break;
                    case '*':
                        result = left * right;
                        break;
                    case '/':
                        if (right == 0m)
                        {
                            ShowError("Деление на ноль невозможно");
                            return false;
                        }
                        result = left / right;
                        break;
                    default:
                        ShowError("Неизвестная операция");
                        return false;
                }

                return true;
            }
            catch (OverflowException)
            {
                ShowError("Переполнение");
                return false;
            }
        }

        private void Backspace()
        {
            if (_hasError || _startNewEntry)
            {
                return;
            }

            string text = _display.Text;
            text = text.Length > 1 ? text.Substring(0, text.Length - 1) : string.Empty;

            if (text.Length == 0 || text == _numberFormat.NegativeSign)
            {
                text = "0";
            }

            SetDisplay(text);
        }

        private void Negate()
        {
            if (_hasError || (_startNewEntry && _pendingOperator.HasValue))
            {
                return;
            }

            if (!TryReadDisplay(out decimal value) || value == 0m)
            {
                return;
            }

            SetDisplay(Format(-value) + (_display.Text.EndsWith(_numberFormat.NumberDecimalSeparator, StringComparison.Ordinal)
                ? _numberFormat.NumberDecimalSeparator
                : string.Empty));
        }

        private void ResetState()
        {
            _accumulator = null;
            _pendingOperator = null;
            _startNewEntry = true;
            _hasError = false;
            _expression.Text = string.Empty;
            SetDisplay("0");
        }

        private void ShowError(string message)
        {
            _hasError = true;
            _accumulator = null;
            _pendingOperator = null;
            _startNewEntry = true;
            _expression.Text = message;
            SetDisplay("Ошибка");
        }

        // ---------- Вспомогательные методы ----------

        private bool TryReadDisplay(out decimal value)
        {
            return decimal.TryParse(
                _display.Text,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                _numberFormat,
                out value);
        }

        private string Format(decimal value)
        {
            return value.ToString(NumberFormatPattern, _numberFormat);
        }

        private void SetDisplay(string text)
        {
            _display.Text = text;
            _display.Font = text.Length > LongTextThreshold ? _smallFont : _bigFont;
        }

        private static int CountDigits(string text)
        {
            int count = 0;
            foreach (char c in text)
            {
                if (c >= '0' && c <= '9')
                {
                    count++;
                }
            }
            return count;
        }

        // ---------- История: сохранение и загрузка ----------

        private void AddHistory(decimal left, char op, decimal right, decimal result)
        {
            string entry = Format(left) + " " + op + " " + Format(right) + " = " + Format(result);
            _historyList.Items.Add(entry);
            _historyList.TopIndex = _historyList.Items.Count - 1;
        }

        private void OnHistoryDoubleClick(object? sender, EventArgs e)
        {
            if (_historyList.SelectedItem is not string entry)
            {
                return;
            }

            int index = entry.LastIndexOf("= ", StringComparison.Ordinal);
            if (index < 0)
            {
                return;
            }

            string value = entry.Substring(index + 2).Trim();
            bool isNumber = decimal.TryParse(
                value,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                _numberFormat,
                out _);
            if (!isNumber)
            {
                return;
            }

            if (_hasError)
            {
                ResetState();
            }

            SetDisplay(value);
            _startNewEntry = !_pendingOperator.HasValue;
        }

        private void OnSaveClick(object? sender, EventArgs e)
        {
            if (_historyList.Items.Count == 0)
            {
                MessageBox.Show(this, "История пуста, сохранять нечего.", "Сохранение",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Filter = "Текстовые файлы (*.txt)|*.txt",
                FileName = "calculator_history.txt",
                DefaultExt = "txt"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                var lines = new List<string>();
                foreach (object item in _historyList.Items)
                {
                    lines.Add(item.ToString() ?? string.Empty);
                }

                File.WriteAllLines(dialog.FileName, lines);
            }
            catch (IOException ex)
            {
                ShowFileError(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowFileError(ex.Message);
            }
        }

        private void OnLoadClick(object? sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Filter = "Текстовые файлы (*.txt)|*.txt",
                CheckFileExists = true
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string[] lines = File.ReadAllLines(dialog.FileName);

                _historyList.Items.Clear();
                foreach (string line in lines)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        _historyList.Items.Add(line.Trim());
                    }
                }

                if (_historyList.Items.Count > 0)
                {
                    _historyList.TopIndex = _historyList.Items.Count - 1;
                }
            }
            catch (IOException ex)
            {
                ShowFileError(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowFileError(ex.Message);
            }
        }

        private void ShowFileError(string message)
        {
            MessageBox.Show(this, "Не удалось выполнить операцию с файлом: " + message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        // ---------- Цветовая схема ----------

        private void ApplyTheme()
        {
            Palette palette = _darkTheme
                ? new Palette
                {
                    Window = Color.FromArgb(32, 32, 32),
                    Button = Color.FromArgb(58, 58, 58),
                    Text = Color.White,
                    Display = Color.FromArgb(20, 20, 20),
                    Border = Color.FromArgb(90, 90, 90)
                }
                : new Palette
                {
                    Window = Color.FromArgb(240, 240, 240),
                    Button = Color.FromArgb(225, 225, 225),
                    Text = Color.Black,
                    Display = Color.White,
                    Border = Color.FromArgb(170, 170, 170)
                };

            BackColor = palette.Window;
            ForeColor = palette.Text;
            ApplyThemeToChildren(this, palette);
        }

        private void ApplyThemeToChildren(Control parent, Palette palette)
        {
            foreach (Control child in parent.Controls)
            {
                if (child is Button button)
                {
                    button.FlatStyle = FlatStyle.Flat;
                    button.FlatAppearance.BorderColor = palette.Border;
                    button.BackColor = palette.Button;
                    button.ForeColor = palette.Text;
                }
                else if (ReferenceEquals(child, _display) || ReferenceEquals(child, _historyList))
                {
                    child.BackColor = palette.Display;
                    child.ForeColor = palette.Text;
                }
                else
                {
                    child.BackColor = palette.Window;
                    child.ForeColor = palette.Text;
                }

                ApplyThemeToChildren(child, palette);
            }
        }
    }
}