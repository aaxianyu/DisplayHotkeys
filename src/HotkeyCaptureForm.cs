using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal sealed class HotkeyCaptureForm : Form
    {
        private readonly Label previewLabel;
        private readonly Button okButton;
        private readonly Font previewFont;
        private Hotkey captured;

        public Hotkey Result
        {
            get { return captured; }
        }

        public HotkeyCaptureForm(string actionName, Hotkey current)
        {
            captured = CloneHotkey(current);

            Text = "设置快捷键 - " + actionName;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(460, 210);
            Font = SystemFonts.MessageBoxFont;
            KeyPreview = true;

            Label title = new Label();
            title.Text = "为“" + actionName + "”设置新的快捷键";
            title.AutoSize = true;
            title.Location = new Point(18, 16);
            Controls.Add(title);

            Label instruction = new Label();
            instruction.Text = "按下组合键（至少包含 Ctrl/Alt/Shift/Win）。Delete 清除，Esc 取消。";
            instruction.AutoSize = true;
            instruction.ForeColor = SystemColors.GrayText;
            instruction.Location = new Point(18, 42);
            Controls.Add(instruction);

            previewFont = new Font(Font.FontFamily, Font.Size + 3, FontStyle.Bold);
            previewLabel = new Label();
            previewLabel.Text = captured.IsEmpty ? "未设置（禁用）" : captured.ToString();
            previewLabel.BorderStyle = BorderStyle.FixedSingle;
            previewLabel.TextAlign = ContentAlignment.MiddleCenter;
            previewLabel.Font = previewFont;
            previewLabel.Location = new Point(18, 72);
            previewLabel.Size = new Size(424, 48);
            Controls.Add(previewLabel);

            Label hint = new Label();
            hint.Text = "录制后点“使用此快捷键”；保存设置时会检查重复和系统占用。";
            hint.AutoSize = true;
            hint.ForeColor = SystemColors.GrayText;
            hint.Location = new Point(18, 128);
            Controls.Add(hint);

            okButton = new Button();
            okButton.Text = "使用此快捷键";
            okButton.DialogResult = DialogResult.OK;
            okButton.Location = new Point(242, 160);
            okButton.Size = new Size(104, 30);
            Controls.Add(okButton);

            Button cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Location = new Point(354, 160);
            cancelButton.Size = new Size(88, 30);
            Controls.Add(cancelButton);

            AcceptButton = okButton;
            CancelButton = cancelButton;
            KeyDown += OnKeyDown;
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            if (e.KeyCode == Keys.Back || e.KeyCode == Keys.Delete)
            {
                captured = new Hotkey();
                previewLabel.Text = "未设置（禁用）";
                okButton.Enabled = true;
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (IsModifierKey(e.KeyCode))
            {
                uint modifiers = GetModifiers(e);
                previewLabel.Text = modifiers == 0
                    ? "继续按一个普通按键…"
                    : FormatModifiers(modifiers) + "…";
                okButton.Enabled = false;
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.None || e.KeyCode == Keys.ProcessKey)
            {
                return;
            }

            uint allModifiers = GetModifiers(e);
            if (allModifiers == 0)
            {
                previewLabel.Text = "需要至少一个修饰键（Ctrl/Alt/Shift/Win）";
                okButton.Enabled = false;
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }

            captured = new Hotkey(allModifiers, e.KeyCode);
            previewLabel.Text = captured.ToString();
            okButton.Enabled = true;
            e.SuppressKeyPress = true;
            e.Handled = true;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && previewFont != null)
            {
                previewFont.Dispose();
            }
        }

        private static Hotkey CloneHotkey(Hotkey hotkey)
        {
            if (hotkey == null || hotkey.IsEmpty)
            {
                return new Hotkey();
            }

            return new Hotkey(hotkey.Modifiers, hotkey.Key);
        }

        private static uint GetModifiers(KeyEventArgs e)
        {
            uint modifiers = 0;
            if ((e.Modifiers & Keys.Control) != 0)
            {
                modifiers |= Hotkey.ModControl;
            }

            if ((e.Modifiers & Keys.Alt) != 0)
            {
                modifiers |= Hotkey.ModAlt;
            }

            if ((e.Modifiers & Keys.Shift) != 0)
            {
                modifiers |= Hotkey.ModShift;
            }

            if (NativeMethods.IsWinKeyDown())
            {
                modifiers |= Hotkey.ModWin;
            }

            return modifiers;
        }

        private static string FormatModifiers(uint modifiers)
        {
            StringBuilder builder = new StringBuilder();
            if ((modifiers & Hotkey.ModControl) != 0)
            {
                builder.Append("Ctrl+");
            }

            if ((modifiers & Hotkey.ModAlt) != 0)
            {
                builder.Append("Alt+");
            }

            if ((modifiers & Hotkey.ModShift) != 0)
            {
                builder.Append("Shift+");
            }

            if ((modifiers & Hotkey.ModWin) != 0)
            {
                builder.Append("Win+");
            }

            return builder.ToString();
        }

        private static bool IsModifierKey(Keys key)
        {
            switch (key)
            {
                case Keys.Control:
                case Keys.ControlKey:
                case Keys.LControlKey:
                case Keys.RControlKey:
                case Keys.Shift:
                case Keys.ShiftKey:
                case Keys.LShiftKey:
                case Keys.RShiftKey:
                case Keys.Alt:
                case Keys.Menu:
                case Keys.LMenu:
                case Keys.RMenu:
                case Keys.LWin:
                case Keys.RWin:
                    return true;
                default:
                    return false;
            }
        }
    }
}
