using System;
using System.Drawing;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal sealed class TimerDurationForm : Form
    {
        private readonly NumericUpDown minutesInput;

        public int Minutes
        {
            get { return (int)minutesInput.Value; }
        }

        public TimerDurationForm(int initialMinutes)
        {
            Text = "自定义空闲时长";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(330, 130);
            Font = SystemFonts.MessageBoxFont;

            Label prompt = new Label();
            prompt.Text = "无操作多少分钟后息屏？";
            prompt.AutoSize = true;
            prompt.Location = new Point(18, 20);
            Controls.Add(prompt);

            minutesInput = new NumericUpDown();
            minutesInput.Minimum = 1;
            minutesInput.Maximum = 720;
            if (initialMinutes < 1)
            {
                initialMinutes = 1;
            }

            if (initialMinutes > 720)
            {
                initialMinutes = 720;
            }

            minutesInput.Value = initialMinutes;
            minutesInput.Location = new Point(150, 18);
            minutesInput.Width = 80;
            Controls.Add(minutesInput);

            Label unit = new Label();
            unit.Text = "分钟";
            unit.AutoSize = true;
            unit.Location = new Point(236, 20);
            Controls.Add(unit);

            Label hint = new Label();
            hint.Text = "范围 1-720 分钟；启用后自动开始计时。";
            hint.AutoSize = true;
            hint.ForeColor = SystemColors.GrayText;
            hint.Location = new Point(18, 54);
            Controls.Add(hint);

            Button okButton = new Button();
            okButton.Text = "启用";
            okButton.DialogResult = DialogResult.OK;
            okButton.Location = new Point(132, 88);
            okButton.Size = new Size(88, 28);
            Controls.Add(okButton);

            Button cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Location = new Point(226, 88);
            cancelButton.Size = new Size(88, 28);
            Controls.Add(cancelButton);

            AcceptButton = okButton;
            CancelButton = cancelButton;
        }
    }
}
