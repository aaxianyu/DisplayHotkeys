using System;
using System.Text;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal sealed class Hotkey
    {
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModShift = 0x0004;
        public const uint ModWin = 0x0008;
        public const uint ModNoRepeat = 0x4000;

        public uint Modifiers;
        public Keys Key;

        public Hotkey()
        {
            Key = Keys.None;
        }

        public Hotkey(uint modifiers, Keys key)
        {
            Modifiers = modifiers;
            Key = key;
        }

        public bool IsEmpty
        {
            get { return Key == Keys.None; }
        }

        public uint RegistrationModifiers
        {
            get { return Modifiers | ModNoRepeat; }
        }

        public static Hotkey Parse(string text)
        {
            Hotkey hotkey;
            string error;
            if (!TryParse(text, out hotkey, out error))
            {
                throw new ArgumentException(error);
            }

            return hotkey;
        }

        public static Hotkey ParseOrDefault(string text, Hotkey fallback)
        {
            Hotkey hotkey;
            string error;
            if (TryParse(text, out hotkey, out error))
            {
                return hotkey;
            }

            AppLog.Info("Invalid hotkey \"" + text + "\": " + error + "; using " + fallback);
            return fallback;
        }

        public static bool TryParse(string text, out Hotkey hotkey, out string error)
        {
            hotkey = new Hotkey();
            error = null;

            if (text == null || text.Trim().Length == 0)
            {
                error = "快捷键为空";
                return false;
            }

            string[] parts = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                error = "快捷键必须包含修饰键和一个按键";
                return false;
            }

            uint modifiers = 0;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string part = parts[i].Trim().ToLowerInvariant();
                switch (part)
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModControl;
                        break;
                    case "alt":
                        modifiers |= ModAlt;
                        break;
                    case "shift":
                        modifiers |= ModShift;
                        break;
                    case "win":
                    case "windows":
                        modifiers |= ModWin;
                        break;
                    default:
                        error = "无法识别的修饰键：" + parts[i].Trim();
                        return false;
                }
            }

            if (modifiers == 0)
            {
                error = "快捷键必须包含 Ctrl/Alt/Shift/Win 中的至少一个";
                return false;
            }

            Keys key;
            if (!TryParseKey(parts[parts.Length - 1].Trim(), out key, out error))
            {
                return false;
            }

            hotkey.Modifiers = modifiers;
            hotkey.Key = key;
            return true;
        }

        public override string ToString()
        {
            if (IsEmpty)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            if ((Modifiers & ModControl) != 0)
            {
                builder.Append("Ctrl+");
            }

            if ((Modifiers & ModAlt) != 0)
            {
                builder.Append("Alt+");
            }

            if ((Modifiers & ModShift) != 0)
            {
                builder.Append("Shift+");
            }

            if ((Modifiers & ModWin) != 0)
            {
                builder.Append("Win+");
            }

            builder.Append(GetKeyName(Key));
            return builder.ToString();
        }

        private static bool TryParseKey(string token, out Keys key, out string error)
        {
            key = Keys.None;
            error = null;

            if (token.Length == 1)
            {
                char character = char.ToUpperInvariant(token[0]);
                if (character >= 'A' && character <= 'Z')
                {
                    key = (Keys)((int)Keys.A + (character - 'A'));
                    return true;
                }

                if (character >= '0' && character <= '9')
                {
                    key = (Keys)((int)Keys.D0 + (character - '0'));
                    return true;
                }
            }

            if (token.Length >= 2 && (token[0] == 'F' || token[0] == 'f'))
            {
                int number;
                if (int.TryParse(token.Substring(1), out number) && number >= 1 && number <= 24)
                {
                    key = (Keys)((int)Keys.F1 + number - 1);
                    return true;
                }
            }

            if (Enum.TryParse<Keys>(token, true, out key) && key != Keys.None)
            {
                if (IsModifierKey(key))
                {
                    error = "不能把修饰键本身作为快捷键按键";
                    return false;
                }

                int code = (int)key;
                if (code <= 0 || code > 255)
                {
                    error = "按键码无效：" + token;
                    return false;
                }

                return true;
            }

            error = "无法识别的按键：" + token;
            return false;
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

        private static string GetKeyName(Keys key)
        {
            if (key >= Keys.A && key <= Keys.Z)
            {
                return ((char)('A' + ((int)key - (int)Keys.A))).ToString();
            }

            if (key >= Keys.D0 && key <= Keys.D9)
            {
                return ((char)('0' + ((int)key - (int)Keys.D0))).ToString();
            }

            if (key >= Keys.F1 && key <= Keys.F24)
            {
                return "F" + (((int)key - (int)Keys.F1) + 1);
            }

            return key.ToString();
        }
    }
}
