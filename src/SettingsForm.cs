using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal sealed class SettingsForm : Form
    {
        private sealed class HotkeyRow
        {
            public string Name;
            public Hotkey Hotkey;
            public TextBox Box;
        }

        private readonly AppSettings original;
        private readonly Func<AppSettings, string> applySettings;
        private readonly List<HotkeyRow> rows = new List<HotkeyRow>();
        private readonly NumericUpDown minutesInput;
        private readonly RadioButton monitorOffRadio;
        private readonly RadioButton externalOnlyRadio;
        private readonly CheckBox idleIgnoreMouseCheck;
        private readonly CheckBox stage2EnabledCheck;
        private readonly CheckBox restoreScreenCheck;
        private readonly NumericUpDown stage2MinutesInput;
        private readonly RadioButton stage2SleepRadio;
        private readonly RadioButton stage2HibernateRadio;

        public SettingsForm(AppSettings current, Func<AppSettings, string> applySettings)
        {
            original = (current ?? new AppSettings()).Clone();
            this.applySettings = applySettings;

            Text = "DisplayHotkeys 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(620, 664);
            Font = SystemFonts.MessageBoxFont;

            GroupBox hotkeyGroup = new GroupBox();
            hotkeyGroup.Text = "快捷键";
            hotkeyGroup.Location = new Point(12, 12);
            hotkeyGroup.Size = new Size(596, 250);
            Controls.Add(hotkeyGroup);

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.Padding = new Padding(8);
            table.ColumnCount = 4;
            table.RowCount = 6;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72));
            for (int i = 0; i < 6; i++)
            {
                table.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            }

            AddHotkeyRow(table, 0, "仅电脑屏幕");
            AddHotkeyRow(table, 1, "仅第二屏幕");
            AddHotkeyRow(table, 2, "扩展");
            AddHotkeyRow(table, 3, "复制");
            AddHotkeyRow(table, 4, "立即关闭显示器");
            AddHotkeyRow(table, 5, "空闲息屏");
            hotkeyGroup.Controls.Add(table);

            Label hotkeyHint = new Label();
            hotkeyHint.Text = "点击“设置”后按下组合键；留空或点“清除”表示禁用该快捷键。";
            hotkeyHint.AutoSize = false;
            hotkeyHint.Location = new Point(14, 268);
            hotkeyHint.Size = new Size(594, 20);
            hotkeyHint.ForeColor = SystemColors.GrayText;
            Controls.Add(hotkeyHint);

            GroupBox timerGroup = new GroupBox();
            timerGroup.Text = "空闲息屏";
            timerGroup.Location = new Point(12, 294);
            timerGroup.Size = new Size(596, 308);
            Controls.Add(timerGroup);

            Label minutesLabel = new Label();
            minutesLabel.Text = "无操作时长";
            minutesLabel.AutoSize = false;
            minutesLabel.Location = new Point(16, 29);
            minutesLabel.Size = new Size(90, 20);
            minutesLabel.TextAlign = ContentAlignment.MiddleLeft;
            timerGroup.Controls.Add(minutesLabel);

            minutesInput = new NumericUpDown();
            minutesInput.Minimum = 1;
            minutesInput.Maximum = 720;
            minutesInput.Location = new Point(112, 26);
            minutesInput.Width = 72;
            timerGroup.Controls.Add(minutesInput);

            Label minutesUnit = new Label();
            minutesUnit.Text = "分钟（1-720）";
            minutesUnit.AutoSize = true;
            minutesUnit.Location = new Point(192, 30);
            timerGroup.Controls.Add(minutesUnit);

            monitorOffRadio = new RadioButton();
            monitorOffRadio.Text = "无操作达到时长后关闭所有显示器（鼠标/键盘可唤醒）";
            monitorOffRadio.AutoSize = true;
            monitorOffRadio.Location = new Point(16, 58);
            timerGroup.Controls.Add(monitorOffRadio);

            externalOnlyRadio = new RadioButton();
            externalOnlyRadio.Text = "无操作达到时长后仅关笔记本屏幕（切换到仅第二屏）";
            externalOnlyRadio.AutoSize = true;
            externalOnlyRadio.Location = new Point(16, 84);
            timerGroup.Controls.Add(externalOnlyRadio);

            idleIgnoreMouseCheck = new CheckBox();
            idleIgnoreMouseCheck.Text = "鼠标操作不重置空闲计时（仅键盘输入重置）";
            idleIgnoreMouseCheck.AutoSize = true;
            idleIgnoreMouseCheck.Location = new Point(16, 110);
            timerGroup.Controls.Add(idleIgnoreMouseCheck);

            Label timerHint = new Label();
            timerHint.Text = "启用/停用请用托盘菜单或快捷键；默认任何鼠标/键盘操作都会重新计时。";
            timerHint.AutoSize = true;
            timerHint.ForeColor = SystemColors.GrayText;
            timerHint.Location = new Point(16, 136);
            timerGroup.Controls.Add(timerHint);

            stage2EnabledCheck = new CheckBox();
            stage2EnabledCheck.Text = "启用第二阶段：无操作更久后自动睡眠/休眠";
            stage2EnabledCheck.AutoSize = true;
            stage2EnabledCheck.Location = new Point(16, 162);
            timerGroup.Controls.Add(stage2EnabledCheck);

            Label stage2MinutesLabel = new Label();
            stage2MinutesLabel.Text = "第二阶段时长";
            stage2MinutesLabel.AutoSize = false;
            stage2MinutesLabel.Location = new Point(16, 191);
            stage2MinutesLabel.Size = new Size(110, 20);
            stage2MinutesLabel.TextAlign = ContentAlignment.MiddleLeft;
            timerGroup.Controls.Add(stage2MinutesLabel);

            stage2MinutesInput = new NumericUpDown();
            stage2MinutesInput.Minimum = 1;
            stage2MinutesInput.Maximum = 720;
            stage2MinutesInput.Location = new Point(132, 188);
            stage2MinutesInput.Width = 72;
            timerGroup.Controls.Add(stage2MinutesInput);

            Label stage2MinutesUnit = new Label();
            stage2MinutesUnit.Text = "分钟（从最后一次操作起算，须大于第一阶段）";
            stage2MinutesUnit.AutoSize = true;
            stage2MinutesUnit.Location = new Point(212, 192);
            timerGroup.Controls.Add(stage2MinutesUnit);

            Panel stage2Panel = new Panel();
            stage2Panel.Location = new Point(16, 218);
            stage2Panel.Size = new Size(560, 56);
            timerGroup.Controls.Add(stage2Panel);

            stage2SleepRadio = new RadioButton();
            stage2SleepRadio.Text = "达到第二阶段时长后进入睡眠（唤醒快，内存保持供电）";
            stage2SleepRadio.AutoSize = true;
            stage2SleepRadio.Location = new Point(0, 2);
            stage2Panel.Controls.Add(stage2SleepRadio);

            stage2HibernateRadio = new RadioButton();
            stage2HibernateRadio.Text = "达到第二阶段时长后进入休眠（写入硬盘断电，电源键唤醒）";
            stage2HibernateRadio.AutoSize = true;
            stage2HibernateRadio.Location = new Point(0, 28);
            stage2Panel.Controls.Add(stage2HibernateRadio);

            restoreScreenCheck = new CheckBox();
            restoreScreenCheck.Text = "睡眠/休眠前先切回仅电脑屏幕（过程保持关屏）";
            restoreScreenCheck.AutoSize = true;
            restoreScreenCheck.Location = new Point(16, 280);
            timerGroup.Controls.Add(restoreScreenCheck);

            Button resetButton = new Button();
            resetButton.Text = "恢复默认";
            resetButton.Location = new Point(12, 612);
            resetButton.Size = new Size(92, 30);
            resetButton.Click += delegate { ApplyValuesToControls(new AppSettings()); };
            Controls.Add(resetButton);

            Button saveButton = new Button();
            saveButton.Text = "保存并应用";
            saveButton.Location = new Point(402, 612);
            saveButton.Size = new Size(104, 30);
            saveButton.Click += OnSave;
            Controls.Add(saveButton);

            Button cancelButton = new Button();
            cancelButton.Text = "取消";
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Location = new Point(514, 612);
            cancelButton.Size = new Size(94, 30);
            Controls.Add(cancelButton);

            AcceptButton = saveButton;
            CancelButton = cancelButton;

            ApplyValuesToControls(original);
        }

        private void AddHotkeyRow(TableLayoutPanel table, int rowIndex, string name)
        {
            Label label = new Label();
            label.Text = name;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Dock = DockStyle.Fill;
            label.AutoSize = false;
            label.Margin = new Padding(3, 0, 3, 0);
            table.Controls.Add(label, 0, rowIndex);

            TextBox box = new TextBox();
            box.ReadOnly = true;
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(3, 7, 3, 7);
            box.BackColor = SystemColors.Window;
            box.TabStop = false;
            table.Controls.Add(box, 1, rowIndex);

            Button setButton = new Button();
            setButton.Text = "设置";
            setButton.Dock = DockStyle.Fill;
            setButton.Margin = new Padding(3, 4, 3, 4);
            table.Controls.Add(setButton, 2, rowIndex);

            Button clearButton = new Button();
            clearButton.Text = "清除";
            clearButton.Dock = DockStyle.Fill;
            clearButton.Margin = new Padding(3, 4, 3, 4);
            table.Controls.Add(clearButton, 3, rowIndex);

            HotkeyRow row = new HotkeyRow();
            row.Name = name;
            row.Hotkey = new Hotkey();
            row.Box = box;
            rows.Add(row);

            setButton.Click += delegate { CaptureHotkey(row); };
            clearButton.Click += delegate
            {
                row.Hotkey = new Hotkey();
                UpdateRow(row);
            };
        }

        private void CaptureHotkey(HotkeyRow row)
        {
            using (HotkeyCaptureForm form = new HotkeyCaptureForm(row.Name, row.Hotkey))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    row.Hotkey = form.Result;
                    UpdateRow(row);
                }
            }
        }

        private static void UpdateRow(HotkeyRow row)
        {
            row.Box.Text = row.Hotkey == null || row.Hotkey.IsEmpty
                ? "未设置"
                : row.Hotkey.ToString();
        }

        private void ApplyValuesToControls(AppSettings source)
        {
            rows[0].Hotkey = CloneHotkey(source.HotkeyInternal);
            rows[1].Hotkey = CloneHotkey(source.HotkeyExternal);
            rows[2].Hotkey = CloneHotkey(source.HotkeyExtend);
            rows[3].Hotkey = CloneHotkey(source.HotkeyClone);
            rows[4].Hotkey = CloneHotkey(source.HotkeyMonitorOff);
            rows[5].Hotkey = CloneHotkey(source.HotkeyTimer);
            foreach (HotkeyRow row in rows)
            {
                UpdateRow(row);
            }

            int minutes = source.TimerMinutes;
            if (minutes < 1)
            {
                minutes = 1;
            }

            if (minutes > 720)
            {
                minutes = 720;
            }

            minutesInput.Value = minutes;
            monitorOffRadio.Checked = source.TimerAction == TimerActionType.MonitorOff;
            externalOnlyRadio.Checked = source.TimerAction == TimerActionType.ExternalOnly;
            idleIgnoreMouseCheck.Checked = source.IdleIgnoreMouse;

            int stage2Minutes = source.Stage2Minutes;
            if (stage2Minutes < 1)
            {
                stage2Minutes = 1;
            }

            if (stage2Minutes > 720)
            {
                stage2Minutes = 720;
            }

            stage2MinutesInput.Value = stage2Minutes;
            stage2EnabledCheck.Checked = source.IdleStage2Enabled;
            stage2SleepRadio.Checked = source.Stage2Action == SuspendActionType.Sleep;
            stage2HibernateRadio.Checked = source.Stage2Action == SuspendActionType.Hibernate;
            restoreScreenCheck.Checked = source.RestoreScreenBeforeSuspend;
        }

        private void OnSave(object sender, EventArgs e)
        {
            AppSettings updated = original.Clone();
            updated.HotkeyInternal = CloneHotkey(rows[0].Hotkey);
            updated.HotkeyExternal = CloneHotkey(rows[1].Hotkey);
            updated.HotkeyExtend = CloneHotkey(rows[2].Hotkey);
            updated.HotkeyClone = CloneHotkey(rows[3].Hotkey);
            updated.HotkeyMonitorOff = CloneHotkey(rows[4].Hotkey);
            updated.HotkeyTimer = CloneHotkey(rows[5].Hotkey);
            updated.TimerMinutes = (int)minutesInput.Value;
            updated.TimerAction = externalOnlyRadio.Checked
                ? TimerActionType.ExternalOnly
                : TimerActionType.MonitorOff;
            updated.IdleIgnoreMouse = idleIgnoreMouseCheck.Checked;
            updated.IdleStage2Enabled = stage2EnabledCheck.Checked;
            updated.Stage2Minutes = (int)stage2MinutesInput.Value;
            updated.Stage2Action = stage2HibernateRadio.Checked
                ? SuspendActionType.Hibernate
                : SuspendActionType.Sleep;
            updated.RestoreScreenBeforeSuspend = restoreScreenCheck.Checked;

            string validationError = ValidateSettings(updated);
            if (validationError != null)
            {
                MessageBox.Show(
                    this,
                    validationError,
                    "无法保存",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string applyError = applySettings == null ? null : applySettings(updated);
                if (applyError != null)
                {
                    MessageBox.Show(
                        this,
                        applyError,
                        "无法应用设置",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Apply settings from dialog failed", ex);
                MessageBox.Show(
                    this,
                    "应用设置时发生错误：\n" + ex.Message,
                    "无法应用设置",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private string ValidateSettings(AppSettings settings)
        {
            Dictionary<string, string> seen =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (HotkeyRow row in rows)
            {
                if (row.Hotkey == null || row.Hotkey.IsEmpty)
                {
                    continue;
                }

                string text = row.Hotkey.ToString();
                Hotkey parsed;
                string parseError;
                if (!Hotkey.TryParse(text, out parsed, out parseError))
                {
                    return "快捷键无效：\n" + text + "\n\n" + parseError;
                }

                string other;
                if (seen.TryGetValue(text, out other))
                {
                    return "快捷键重复：\n" + text +
                           "\n\n同时用于“" + other + "”和“" + row.Name + "”。";
                }

                seen[text] = row.Name;
            }

            if (settings.TimerMinutes < 1 || settings.TimerMinutes > 720)
            {
                return "空闲时长必须在 1-720 分钟之间。";
            }

            if (settings.IdleStage2Enabled &&
                (settings.Stage2Minutes < 1 || settings.Stage2Minutes > 720))
            {
                return "第二阶段时长必须在 1-720 分钟之间。";
            }

            if (settings.IdleStage2Enabled && settings.Stage2Minutes <= settings.TimerMinutes)
            {
                return "第二阶段时长（" + settings.Stage2Minutes +
                       " 分钟）必须大于第一阶段熄屏时长（" + settings.TimerMinutes + " 分钟）。";
            }

            return null;
        }

        private static Hotkey CloneHotkey(Hotkey hotkey)
        {
            if (hotkey == null || hotkey.IsEmpty)
            {
                return new Hotkey();
            }

            return new Hotkey(hotkey.Modifiers, hotkey.Key);
        }
    }
}
