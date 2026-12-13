using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SnapTapCS2
{
    [DataContract]
    public class KeyBind
    {
        [DataMember]
        public ushort ScanCode { get; set; }

        [DataMember]
        public bool Extended { get; set; }

        [DataMember]
        public uint VkCode { get; set; }

        [DataMember]
        public string Label { get; set; }

        public KeyBind()
        {
            Label = "?";
        }

        public KeyBind(ushort scanCode, bool extended, uint vkCode, string label)
        {
            ScanCode = scanCode;
            Extended = extended;
            VkCode = vkCode;
            Label = label;
        }

        public KeyBind Clone()
        {
            return new KeyBind(ScanCode, Extended, VkCode, Label);
        }

        public bool Matches(ushort scanCode, bool extended)
        {
            return ScanCode == scanCode && Extended == extended;
        }

        public bool Matches(KeyBind other)
        {
            return other != null && ScanCode == other.ScanCode && Extended == other.Extended;
        }
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember]
        public bool Enabled { get; set; }

        [DataMember]
        public bool SnapTapAD { get; set; }

        [DataMember]
        public bool SnapTapWS { get; set; }

        [DataMember]
        public bool AutoStopAD { get; set; }

        [DataMember]
        public bool AutoStopWS { get; set; }

        [DataMember]
        public bool DisableAutoStopOnCrouch { get; set; }

        [DataMember]
        public int StopHoldMs { get; set; }

        [DataMember]
        public int MinMoveMs { get; set; }

        [DataMember]
        public bool OnlyCS2 { get; set; }

        [DataMember]
        public bool SoundFeedback { get; set; }

        [DataMember]
        public bool MinimizeToTrayOnClose { get; set; }

        [DataMember]
        public bool LightTheme { get; set; }

        [DataMember]
        public KeyBind KeyLeft { get; set; }

        [DataMember]
        public KeyBind KeyRight { get; set; }

        [DataMember]
        public KeyBind KeyForward { get; set; }

        [DataMember]
        public KeyBind KeyBackward { get; set; }

        [DataMember]
        public KeyBind HotkeyToggleAll { get; set; }

        [DataMember]
        public KeyBind HotkeyToggleAutoStop { get; set; }

        public static AppConfig CreateDefault()
        {
            AppConfig cfg = new AppConfig();
            cfg.Enabled = true;
            cfg.SnapTapAD = true;
            cfg.SnapTapWS = false;
            cfg.AutoStopAD = true;
            cfg.AutoStopWS = false;
            cfg.DisableAutoStopOnCrouch = false;
            cfg.StopHoldMs = 70;
            cfg.MinMoveMs = 60;
            cfg.OnlyCS2 = true;
            cfg.SoundFeedback = true;
            cfg.MinimizeToTrayOnClose = true;
            cfg.LightTheme = false;

            cfg.KeyLeft = new KeyBind(0x1E, false, 0x41, "A");
            cfg.KeyRight = new KeyBind(0x20, false, 0x44, "D");
            cfg.KeyForward = new KeyBind(0x11, false, 0x57, "W");
            cfg.KeyBackward = new KeyBind(0x1F, false, 0x53, "S");
            cfg.HotkeyToggleAll = new KeyBind(0x42, false, 0x77, "F8");
            cfg.HotkeyToggleAutoStop = new KeyBind(0x43, false, 0x78, "F9");
            return cfg;
        }

        public void Normalize()
        {
            AppConfig def = CreateDefault();
            if (StopHoldMs < 20) StopHoldMs = 20;
            if (StopHoldMs > 150) StopHoldMs = 150;
            if (MinMoveMs < 0) MinMoveMs = 0;
            if (MinMoveMs > 200) MinMoveMs = 200;

            if (KeyLeft == null || KeyLeft.ScanCode == 0) KeyLeft = def.KeyLeft;
            if (KeyRight == null || KeyRight.ScanCode == 0) KeyRight = def.KeyRight;
            if (KeyForward == null || KeyForward.ScanCode == 0) KeyForward = def.KeyForward;
            if (KeyBackward == null || KeyBackward.ScanCode == 0) KeyBackward = def.KeyBackward;
            if (HotkeyToggleAll == null || HotkeyToggleAll.ScanCode == 0) HotkeyToggleAll = def.HotkeyToggleAll;
            if (HotkeyToggleAutoStop == null || HotkeyToggleAutoStop.ScanCode == 0) HotkeyToggleAutoStop = def.HotkeyToggleAutoStop;
        }

        public AppConfig Clone()
        {
            AppConfig copy = new AppConfig();
            copy.Enabled = Enabled;
            copy.SnapTapAD = SnapTapAD;
            copy.SnapTapWS = SnapTapWS;
            copy.AutoStopAD = AutoStopAD;
            copy.AutoStopWS = AutoStopWS;
            copy.DisableAutoStopOnCrouch = DisableAutoStopOnCrouch;
            copy.StopHoldMs = StopHoldMs;
            copy.MinMoveMs = MinMoveMs;
            copy.OnlyCS2 = OnlyCS2;
            copy.SoundFeedback = SoundFeedback;
            copy.MinimizeToTrayOnClose = MinimizeToTrayOnClose;
            copy.LightTheme = LightTheme;
            copy.KeyLeft = KeyLeft.Clone();
            copy.KeyRight = KeyRight.Clone();
            copy.KeyForward = KeyForward.Clone();
            copy.KeyBackward = KeyBackward.Clone();
            copy.HotkeyToggleAll = HotkeyToggleAll.Clone();
            copy.HotkeyToggleAutoStop = HotkeyToggleAutoStop.Clone();
            return copy;
        }

        public static string GetConfigPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string localPath = Path.Combine(exeDir, "config.json");
            if (IsDirectoryWritable(exeDir))
                return localPath;

            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "SnapTapPro");
            try
            {
                Directory.CreateDirectory(appDataDir);
                return Path.Combine(appDataDir, "config.json");
            }
            catch
            {
                return localPath;
            }
        }

        private static bool IsDirectoryWritable(string dir)
        {
            try
            {
                string probe = Path.Combine(dir, ".write_test_" + Guid.NewGuid().ToString("N"));
                using (FileStream fs = File.Create(probe, 1, FileOptions.DeleteOnClose))
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static AppConfig Load()
        {
            string path = GetConfigPath();
            if (!File.Exists(path))
            {
                string fallbackLocal = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
                if (fallbackLocal != path && File.Exists(fallbackLocal))
                {
                    path = fallbackLocal;
                }
                else
                {
                    AppConfig fresh = CreateDefault();
                    fresh.Save();
                    return fresh;
                }
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
                    AppConfig cfg = ser.ReadObject(ms) as AppConfig;
                    if (cfg == null)
                        return CreateDefault();
                    cfg.Normalize();
                    return cfg;
                }
            }
            catch
            {
                return CreateDefault();
            }
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
                    ser.WriteObject(ms, this);
                    File.WriteAllText(path, Encoding.UTF8.GetString(ms.ToArray()), Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }
}
