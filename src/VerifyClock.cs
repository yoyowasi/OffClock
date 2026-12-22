using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OffClock
{
    internal static class VerifyClock
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Application.EnableVisualStyles();
                VerifyFormats();
                VerifySchedule();
                VerifyPayEstimate();
                VerifyReleaseCheck();
                VerifyUpdateFailure(args[0]);
                VerifySettings(args[0]);
                VerifyLoginStartup(args[0]);
                VerifyMonitorSelection();
                VerifyPinnedPlacement();
                VerifyPowerResume();
                VerifyColors();
                VerifyAppearance();
                VerifyThemes();
                VerifyProgressColor(args[0]);
                VerifyFinishReminder();
                VerifyFinishNotice();
                VerifyLunchBreak();
                VerifyLunchSettings(args[0]);
                VerifyLunchDialog();
                VerifyLunchReminder();
                VerifyLunchNotice();
                VerifyMilestones();
                VerifyLunchStrip();
                VerifyWorkWeek();
                VerifyHolidays(args[0]);
                VerifyWorkCalendar();
                VerifyDayOffCountdown();
                VerifyOvertime();
                VerifyHalfDays();
                VerifyTodayOverride();
                VerifyPayday();
                VerifyReminderParsing(args[0]);
                VerifyReminderTimes();
                VerifyCalendarSettings(args[0]);
                VerifyCalendarDialog();
                VerifyRegressions();
                Console.WriteLine("Verified countdown, lunch break, work calendar, reminders, settings, placement, power-resume messages, appearance, and silent notifications.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        // Settings controls sit on tab pages, so look them up through the whole tree.
        private static T Find<T>(Form dialog, string name) where T : Control
        {
            return (T)dialog.Controls.Find(name, true).Single();
        }

        // PerformClick is ignored for a control on a hidden tab page: show its tab first.
        private static void Click(Button button)
        {
            var page = button.Parent as TabPage;
            if (page != null) ((TabControl)page.Parent).SelectedTab = page;
            Require(button.CanSelect, button.Name + " must be clickable");
            button.PerformClick();
        }

        private static string NormalizeLines(string text)
        {
            return text.Trim().Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", Environment.NewLine);
        }

        private static void VerifyLoginStartup(string folder)
        {
            string testFolder = Path.Combine(folder, "startup-" + Guid.NewGuid().ToString("N"));
            string shortcut = Path.Combine(testFolder, "OffClock.lnk");
            var startup = new LoginStartup(testFolder, Application.ExecutablePath);
            try
            {
                Require(!startup.Registered, "Startup must default to off");
                using (var dialog = new ClockSettingsDialog(ClockSettings.Default, null, false))
                {
                    dialog.StoreSettings = delegate { startup.Save(dialog.StartAtLogin, delegate { }); };
                    dialog.Shown += delegate
                    {
                        (Find<CheckBox>(dialog, "StartAtLogin")).Checked = true;
                        dialog.AcceptButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.OK && startup.Registered, "Register on Save");
                }
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
                try
                {
                    dynamic link = shell.CreateShortcut(shortcut);
                    try
                    {
                        Require(string.Equals((string)link.TargetPath, Application.ExecutablePath,
                            StringComparison.OrdinalIgnoreCase), "Shortcut must target the running executable");
                    }
                    finally { Marshal.ReleaseComObject((object)link); }
                }
                finally { Marshal.ReleaseComObject((object)shell); }
                using (var dialog = new ClockSettingsDialog(ClockSettings.Default, null, startup.Registered))
                {
                    Require(dialog.StartAtLogin, "Reopen must show registered state");
                    dialog.StoreSettings = delegate { throw new InvalidOperationException("Cancel saved"); };
                    dialog.Shown += delegate
                    {
                        (Find<CheckBox>(dialog, "StartAtLogin")).Checked = false;
                        dialog.CancelButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.Cancel && startup.Registered, "Cancel kept startup");
                }
                try { startup.Save(false, delegate { throw new IOException("Test failed settings write"); }); }
                catch (IOException) { }
                Require(startup.Registered, "Restore startup if settings save fails");
                startup.Save(false, delegate { });
                Require(!startup.Registered, "Disable startup");
            }
            finally
            {
                File.Delete(shortcut);
                if (Directory.Exists(testFolder)) Directory.Delete(testFolder);
            }
        }

        private static void VerifyFormats()
        {
            var remaining = new Countdown(TimeSpan.FromHours(3.2), 0.5);
            Require(remaining.Seconds == "03:12:00" && remaining.Milliseconds == ".000", "Composite time");
            CheckTotal(remaining, DisplayMode.Hours, "3.2", "시");
            CheckTotal(remaining, DisplayMode.Minutes, "192", "분");
            CheckTotal(remaining, DisplayMode.Seconds, "11,520", "초");
            CheckTotal(remaining, DisplayMode.Milliseconds, "11,520,000", "밀리초");
            var fortyTwo = new Countdown(TimeSpan.FromSeconds(42), 0.75);
            CheckTotal(fortyTwo, DisplayMode.Binary, "0b101010", "초");
            CheckTotal(fortyTwo, DisplayMode.Octal, "0o52", "초");
            CheckTotal(fortyTwo, DisplayMode.Hexadecimal, "0x2A", "초");
            var lastTick = new Countdown(TimeSpan.FromTicks(1), 0.99);
            CheckTotal(lastTick, DisplayMode.Hours, "<0.1", "시");
            CheckTotal(lastTick, DisplayMode.Minutes, "1", "분");
            CheckTotal(lastTick, DisplayMode.Seconds, "1", "초");
            CheckTotal(lastTick, DisplayMode.Milliseconds, "1", "밀리초");
            CheckTotal(lastTick, DisplayMode.Binary, "0b1", "초");
            CheckTotal(lastTick, DisplayMode.Octal, "0o1", "초");
            CheckTotal(lastTick, DisplayMode.Hexadecimal, "0x1", "초");
            var finished = new Countdown(TimeSpan.Zero, 1);
            CheckTotal(finished, DisplayMode.Hours, "0.0", "시");
            CheckTotal(finished, DisplayMode.Milliseconds, "0", "밀리초");
            CheckTotal(finished, DisplayMode.Binary, "0b0", "초");
            CheckTotal(finished, DisplayMode.Octal, "0o0", "초");
            CheckTotal(finished, DisplayMode.Hexadecimal, "0x0", "초");
        }

        private static void CheckTotal(Countdown remaining, DisplayMode mode, string value, string expectedUnit)
        {
            string unit;
            Require(remaining.FormatTotal(mode, out unit) == value && unit == expectedUnit, "Total " + mode);
        }

        private static void VerifySchedule()
        {
            var date = new DateTime(2026, 11, 20);
            Countdown beforeWork = Schedule.Default.At(date.AddHours(8));
            Require(beforeWork.Remaining == TimeSpan.FromHours(10) && beforeWork.Progress == 0,
                "Countdown and progress before a daytime shift");
            Countdown daytime = Schedule.Default.At(date.AddHours(14));
            Require(daytime.Remaining == TimeSpan.FromHours(4) && Math.Abs(daytime.Progress - 5.0 / 9) < 0.0001,
                "Countdown and progress during a daytime shift");

            var nightShift = new Schedule(TimeSpan.FromHours(22), TimeSpan.FromHours(6));
            Countdown beforeMidnight = nightShift.At(date.AddHours(23));
            Countdown afterMidnight = nightShift.At(date.AddDays(1).AddHours(2));
            Countdown finished = nightShift.At(date.AddDays(1).AddHours(6));
            Require(beforeMidnight.Remaining == TimeSpan.FromHours(7) && beforeMidnight.Progress == 0.125 &&
                afterMidnight.Remaining == TimeSpan.FromHours(4) && afterMidnight.Progress == 0.5 &&
                finished.Finished && finished.Progress == 1, "Countdown and progress across midnight until the shift ends");
        }

        private static void VerifySettings(string folder)
        {
            string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt");
            var store = new SettingsFile(path);
            try
            {
                File.WriteAllLines(path, new[] { "09:20", "18:30" });
                ClockSettings legacy = store.Load();
                Require(legacy.Schedule.Start == new TimeSpan(9, 20, 0) &&
                    legacy.Display == DisplayMode.Clock && legacy.Monitor == "",
                    "Legacy settings were not preserved");
                RequireDefaultAppearance(legacy, "Two-line settings");

                File.WriteAllLines(path, new[] { "09:20", "18:30", "Minutes", "legacy-monitor" });
                ClockSettings previous = store.Load();
                Require(previous.Display == DisplayMode.Minutes && previous.Monitor == "legacy-monitor",
                    "Four-line settings did not preserve display and monitor");
                RequireDefaultAppearance(previous, "Four-line settings");

                File.WriteAllLines(path, new[] { "09:20", "18:30", "Minutes", "legacy-monitor", "bad", "bad", "bad", "bad" });
                ClockSettings malformed = store.Load();
                Require(malformed.Schedule.End == legacy.Schedule.End && malformed.Display == previous.Display &&
                    malformed.Monitor == previous.Monitor, "Malformed appearance erased existing settings");
                RequireDefaultAppearance(malformed, "Malformed appearance settings");

                Screen target = FirstSecondary() ?? Screen.PrimaryScreen;
                using (var dialog = new ClockSettingsDialog(legacy, null))
                {
                    var display = Find<ComboBox>(dialog, "DisplayMode");
                    var monitor = Find<ComboBox>(dialog, "Monitor");
                    var theme = Find<ComboBox>(dialog, "Theme");
                    var transparency = Find<TrackBar>(dialog, "Transparency");
                    var showProgress = Find<CheckBox>(dialog, "ShowProgress");
                    var notifyAtEnd = Find<CheckBox>(dialog, "NotifyAtEnd");
                    Require(display.Items.Count == 10 && display.SelectedIndex == 0 &&
                        display.Items[1].ToString() == "시간만" && display.Items[9].ToString() == "월급날 D-day", "Format selector");
                    Require(monitor.Items.Count == Screen.AllScreens.Length + 1 && monitor.SelectedIndex == 0,
                        "Monitor selector");
                    Require(transparency.Minimum == 0 && transparency.Maximum == 70 && transparency.Value == 0 &&
                        showProgress.Checked && !notifyAtEnd.Checked && theme.SelectedIndex == (int)ClockTheme.Dark,
                        "Default appearance controls");
                    string[] themeLabels =
                    {
                        "다크", "라이트", "벚꽃", "바다", "숲", "노을",
                        "피카츄", "도라에몽", "짱구", "스폰지밥", "숲의 모험"
                    };
                    Require(theme.Items.Count == themeLabels.Length, "Theme combo must list every theme");
                    for (int i = 0; i < themeLabels.Length; i++)
                        Require(theme.Items[i].ToString() == themeLabels[i], "Theme label " + i);
                    var previewChanges = new List<Tuple<int, bool, ClockTheme, int>>();
                    dialog.PreviewAppearance = (value, visible, selected, barColor) =>
                        previewChanges.Add(Tuple.Create(value, visible, selected, barColor.ToArgb()));
                    dialog.StoreSettings = store.Save;
                    dialog.Shown += delegate
                    {
                        display.SelectedIndex = (int)DisplayMode.Earnings;
                        var salaryInput = Find<TextBox>(dialog, "AnnualSalary");
                        var salaryText = Find<Label>(dialog, "AnnualSalaryInKorean");
                        salaryInput.Text = "123456789";
                        Require(salaryText.Text == "일억 이천삼백사십오만 육천칠백팔십구 원", "Preview reads 억 and 만");
                        salaryInput.Text = "50,400,000";
                        Require(salaryText.Text == "오천사십만 원", "Preview updates while typing");
                        int updateClicks = 0;
                        dialog.CheckForUpdate = delegate { updateClicks++; };
                        Click(Find<Button>(dialog, "CheckForUpdate"));
                        Require(updateClicks == 1, "Manual update button must invoke the action");
                        (Find<CheckBox>(dialog, "AutoUpdates")).Checked = true;
                        monitor.SelectedIndex = target.Primary ? 1 : 2;
                        transparency.Value = ClockSettings.MaxTransparency;
                        showProgress.Checked = false;
                        theme.SelectedIndex = (int)ClockTheme.Light;
                        notifyAtEnd.Checked = true;
                        dialog.AcceptButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.OK, "Save did not close settings");
                    Require(previewChanges.SequenceEqual(new[]
                    {
                        Tuple.Create(70, true, ClockTheme.Dark, Color.Empty.ToArgb()),
                        Tuple.Create(70, false, ClockTheme.Dark, Color.Empty.ToArgb()),
                        Tuple.Create(70, false, ClockTheme.Light, Color.Empty.ToArgb())
                    }), "Transparency, progress and theme must preview their values");
                }
                ClockSettings saved = store.Load();
                Require(saved.Schedule.Start == legacy.Schedule.Start && saved.Schedule.End == legacy.Schedule.End &&
                    saved.Display == DisplayMode.Earnings && saved.Monitor == target.DeviceName &&
                    saved.AnnualSalary == 50400000 && saved.AutoUpdate,
                    "Saved display or schedule was lost");
                Require(saved.Transparency == 70 && !saved.ShowProgress && saved.NotifyAtEnd && saved.Theme == ClockTheme.Light,
                    "Saved appearance or reminder settings were lost");

                string[] savedLines = File.ReadAllLines(path);
                Require(savedLines.Length == 18 && savedLines[0] == "09:20" && savedLines[1] == "18:30" &&
                    savedLines[2] == "Earnings" && savedLines[3] == target.DeviceName && savedLines[11] == "Theme" &&
                    savedLines[12] == "Off 12:00-13:00" && savedLines[13] == "False" && savedLines[14] == "1111100" &&
                    savedLines[15] == "True" && savedLines[16] == "0" && savedLines[17] == "",
                    "Existing settings fields must keep their positions and the newer fields must write their defaults");
                string savedUpdateMode = savedLines[10];
                savedLines[10] = "True";
                File.WriteAllLines(path, savedLines);
                Require(!store.Load().AutoUpdate, "Old check-only preference must not opt in to installation");
                savedLines[10] = savedUpdateMode;
                File.WriteAllLines(path, savedLines);

                File.WriteAllLines(path, savedLines.Take(11));
                RequireSameExceptColor(store.Load(), saved, "Eleven-line settings");
                foreach (string badColor in new[] { "#ZZZ", "red" })
                {
                    savedLines[11] = badColor;
                    File.WriteAllLines(path, savedLines);
                    RequireSameExceptColor(store.Load(), saved, "Malformed progress color " + badColor);
                }
                savedLines[11] = "#123456";
                File.WriteAllLines(path, savedLines);
                ClockSettings coloredSettings = store.Load();
                Require(coloredSettings.ProgressColor.ToArgb() == Color.FromArgb(255, 18, 52, 86).ToArgb() &&
                    coloredSettings.Theme == ClockTheme.Light && coloredSettings.Transparency == 70,
                    "A hex progress color must load as an opaque color without disturbing other fields");
                savedLines[11] = "Theme";
                File.WriteAllLines(path, savedLines);
                using (var dialog = new ClockSettingsDialog(saved, null))
                {
                    var transparency = Find<TrackBar>(dialog, "Transparency");
                    var theme = Find<ComboBox>(dialog, "Theme");
                    var showProgress = Find<CheckBox>(dialog, "ShowProgress");
                    var notifyAtEnd = Find<CheckBox>(dialog, "NotifyAtEnd");
                    Require(transparency.Value == 70 && !showProgress.Checked && notifyAtEnd.Checked &&
                        theme.SelectedIndex == (int)ClockTheme.Light,
                        "Appearance and reminder settings did not load into the dialog");
                    bool storeCalled = false;
                    dialog.StoreSettings = delegate { storeCalled = true; };
                    dialog.Shown += delegate
                    {
                        transparency.Value = 0;
                        showProgress.Checked = true;
                        notifyAtEnd.Checked = false;
                        theme.SelectedIndex = (int)ClockTheme.Dark;
                        dialog.CancelButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.Cancel && !storeCalled,
                        "Cancel should close the dialog without committing changes");
                }
                Require(store.Load().Theme == ClockTheme.Light, "Cancel must keep the saved theme");
                foreach (ClockTheme mascotTheme in MascotThemes)
                {
                    store.Save(new ClockSettings(ClockSettings.Default.Schedule, DisplayMode.Clock, theme: mascotTheme));
                    Require(File.ReadAllLines(path)[7] == mascotTheme.ToString() && store.Load().Theme == mascotTheme,
                        mascotTheme + " must round-trip by name in settings");
                }
                string[] removedThemes = { "Cat", "Bear", "Rabbit", "Penguin", "Chick", "6", "7", "8", "9", "10" };
                string[] compatibilityLines = File.ReadAllLines(path);
                foreach (string removedTheme in removedThemes)
                {
                    compatibilityLines[7] = removedTheme;
                    File.WriteAllLines(path, compatibilityLines);
                    Require(store.Load().Theme == ClockTheme.Dark, removedTheme + " must fall back to the default theme");
                }
                compatibilityLines[7] = "11";
                File.WriteAllLines(path, compatibilityLines);
                Require(store.Load().Theme == ClockTheme.Pikachu, "Existing numeric character theme must still load");
            }
            finally { File.Delete(path); }
        }

        private static void RequireDefaultAppearance(ClockSettings settings, string scenario)
        {
            Require(settings.Transparency == 0 && settings.ShowProgress && !settings.NotifyAtEnd &&
                settings.Theme == ClockTheme.Dark && settings.ProgressColor.IsEmpty,
                scenario + " should use default appearance and reminder settings");
        }

        private static void RequireSameExceptColor(ClockSettings actual, ClockSettings expected, string scenario)
        {
            Require(actual.ProgressColor.IsEmpty, scenario + " must load an empty progress color");
            Require(actual.Schedule.Start == expected.Schedule.Start && actual.Schedule.End == expected.Schedule.End &&
                actual.Display == expected.Display && actual.Monitor == expected.Monitor &&
                actual.AnnualSalary == expected.AnnualSalary && actual.AutoUpdate == expected.AutoUpdate &&
                actual.Transparency == expected.Transparency && actual.ShowProgress == expected.ShowProgress &&
                actual.NotifyAtEnd == expected.NotifyAtEnd && actual.Theme == expected.Theme &&
                actual.ShowOvertime == expected.ShowOvertime && actual.WorkDays == expected.WorkDays &&
                actual.SkipHolidays == expected.SkipHolidays && actual.Payday == expected.Payday,
                scenario + " must not disturb the other settings");
        }

        private static Color Accent(ClockPalette palette, TimeSpan remaining)
        {
            if (remaining > TimeSpan.Zero && remaining <= TimeSpan.FromMinutes(10)) return palette.Urgent;
            if (remaining > TimeSpan.Zero && remaining <= TimeSpan.FromMinutes(30)) return palette.Soon;
            return palette.Normal;
        }

        private static readonly ClockTheme[] MascotThemes =
        {
            ClockTheme.Pikachu, ClockTheme.Doraemon, ClockTheme.ShinChan, ClockTheme.SpongeBob, ClockTheme.ForestAdventure
        };

        private static void VerifyThemes()
        {
            var themes = (ClockTheme[])Enum.GetValues(typeof(ClockTheme));
            var standardThemes = new[]
            {
                ClockTheme.Dark, ClockTheme.Light, ClockTheme.Sakura, ClockTheme.Ocean, ClockTheme.Forest, ClockTheme.Sunset
            };
            var expectedThemes = standardThemes.Concat(MascotThemes).ToArray();
            Require(themes.SequenceEqual(expectedThemes) && expectedThemes.Select(theme => (int)theme)
                .SequenceEqual(Enumerable.Range(0, standardThemes.Length).Concat(Enumerable.Range(11, MascotThemes.Length))),
                "Theme enum order");
            ClockPalette dark = ClockPalette.For(ClockTheme.Dark);
            ClockPalette light = ClockPalette.For(ClockTheme.Light);
            Require(dark.Background.ToArgb() == Color.FromArgb(26, 32, 43).ToArgb() &&
                dark.Track.ToArgb() == Color.FromArgb(60, 72, 90).ToArgb() &&
                dark.Normal.ToArgb() == Color.FromArgb(123, 232, 184).ToArgb() &&
                dark.Soon.ToArgb() == Color.FromArgb(255, 194, 134).ToArgb() &&
                dark.Urgent.ToArgb() == Color.FromArgb(255, 106, 112).ToArgb(), "Dark palette is unchanged");
            Require(light.Background.ToArgb() == Color.FromArgb(246, 248, 251).ToArgb() &&
                light.Urgent.ToArgb() == Color.FromArgb(181, 30, 54).ToArgb(), "Light palette is unchanged");

            var backgrounds = new HashSet<int>();
            Color custom = Color.FromArgb(18, 52, 86);
            var states = new[]
            {
                TimeSpan.FromMinutes(90), TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(10), TimeSpan.Zero
            };
            using (var strip = new ClockStrip(1))
            using (var bitmap = new Bitmap(strip.Width, strip.Height))
            using (var running = new Bitmap(strip.Width, strip.Height))
            using (var finished = new Bitmap(strip.Width, strip.Height))
            {
                foreach (ClockTheme theme in themes)
                {
                    ClockPalette palette = ClockPalette.For(theme);
                    Require(backgrounds.Add(palette.Background.ToArgb()), theme + " must have its own background");

                    strip.SetAppearance(0, true, theme);
                    foreach (TimeSpan remaining in states)
                    {
                        strip.Display(new Countdown(remaining, 0.75), DisplayMode.Clock);
                        strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                        Require(bitmap.GetPixel(47, 4).ToArgb() == palette.Background.ToArgb(), theme + " background at " + remaining);
                        Require(bitmap.GetPixel(210, 28).ToArgb() == palette.Track.ToArgb(), theme + " rail at " + remaining);
                        Require(bitmap.GetPixel(20, 28).ToArgb() == Accent(palette, remaining).ToArgb(),
                            theme + " state accent at " + remaining);
                    }

                    strip.SetAppearance(0, true, theme, custom);
                    foreach (TimeSpan remaining in states)
                    {
                        strip.Display(new Countdown(remaining, 0.75), DisplayMode.Clock);
                        strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                        Require(bitmap.GetPixel(20, 28).ToArgb() == Color.FromArgb(255, 18, 52, 86).ToArgb(),
                            theme + " custom fill at " + remaining);
                        Require(bitmap.GetPixel(210, 28).ToArgb() == palette.Track.ToArgb(),
                            theme + " custom rail at " + remaining);
                        Require(bitmap.GetPixel(47, 4).ToArgb() == palette.Background.ToArgb(),
                            theme + " custom background at " + remaining);
                    }
                    strip.SetAppearance(0, true, theme, Color.Empty);
                    strip.Display(new Countdown(TimeSpan.FromMinutes(10), 0.75), DisplayMode.Clock);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    Require(bitmap.GetPixel(20, 28).ToArgb() == palette.Urgent.ToArgb(),
                        theme + " must return to the state accent when the custom color is cleared");

                    strip.Display(new Countdown(TimeSpan.FromHours(1), 0.75), DisplayMode.Clock);
                    strip.DrawToBitmap(running, strip.ClientRectangle);
                    strip.Display(new Countdown(TimeSpan.Zero, 1), DisplayMode.Clock);
                    strip.DrawToBitmap(finished, strip.ClientRectangle);
                    int different = 0, drawn = 0;
                    for (int x = 6; x <= 28; x++)
                        for (int y = 2; y <= 24; y++)
                        {
                            if (running.GetPixel(x, y).ToArgb() != finished.GetPixel(x, y).ToArgb()) different++;
                            if (running.GetPixel(x, y).ToArgb() != palette.Background.ToArgb()) drawn++;
                        }
                    Require(different > 0, theme + " icon must look different when finished");
                    if (Array.IndexOf(MascotThemes, theme) >= 0)
                    {
                        Require(drawn > 0, theme + " must draw a mascot in the icon area");
                        VerifyMascotStages(strip, theme);
                    }
                }
            }
        }

        private static void VerifyMascotStages(ClockStrip strip, ClockTheme theme)
        {
            strip.SetAppearance(0, true, theme);
            var remainings = new[]
            {
                TimeSpan.FromHours(1), TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5), TimeSpan.Zero
            };
            var names = new[] { "calm", "blush", "sweat", "finished" };
            var renders = new List<int[]>();
            var sweatFound = new bool[remainings.Length];
            using (var bitmap = new Bitmap(strip.Width, strip.Height))
            {
                for (int stage = 0; stage < remainings.Length; stage++)
                {
                    double progress = remainings[stage] == TimeSpan.Zero ? 1 : 0.75;
                    strip.Display(new Countdown(remainings[stage], progress), DisplayMode.Clock);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    var pixels = new List<int>();
                    for (int x = 6; x <= 28; x++)
                        for (int y = 2; y <= 24; y++)
                            pixels.Add(bitmap.GetPixel(x, y).ToArgb());
                    renders.Add(pixels.ToArray());
                    for (int x = 23; x <= 28; x++)
                        for (int y = 7; y <= 13; y++)
                        {
                            Color pixel = bitmap.GetPixel(x, y);
                            if (Math.Abs(pixel.R - 91) <= 12 && Math.Abs(pixel.G - 184) <= 12 && Math.Abs(pixel.B - 245) <= 12)
                                sweatFound[stage] = true;
                        }
                }
            }
            for (int a = 0; a < renders.Count; a++)
                for (int b = a + 1; b < renders.Count; b++)
                    Require(!renders[a].SequenceEqual(renders[b]),
                        theme + " mascot must differ between " + names[a] + " and " + names[b]);
            Require(!sweatFound[0] && !sweatFound[1] && sweatFound[2],
                theme + " sweat drop must appear only in the last ten minutes");
        }

        private static void VerifyProgressColor(string folder)
        {
            string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".txt");
            var store = new SettingsFile(path);
            Color custom = Color.FromArgb(18, 52, 86);
            int customArgb = Color.FromArgb(255, 18, 52, 86).ToArgb();
            int pikachuNormal = ClockPalette.For(ClockTheme.Pikachu).Normal.ToArgb();
            try
            {
                var previews = new List<Tuple<int, bool, ClockTheme, int>>();
                Color requested = Color.Empty;
                using (var dialog = new ClockSettingsDialog(ClockSettings.Default, null))
                {
                    var theme = Find<ComboBox>(dialog, "Theme");
                    var showProgress = Find<CheckBox>(dialog, "ShowProgress");
                    var pick = Find<Button>(dialog, "ProgressColor");
                    var reset = Find<Button>(dialog, "ResetProgressColor");
                    var swatch = Find<Label>(dialog, "ProgressColorSwatch");
                    Require(pick.Text == "색 변경" && reset.Text == "기본값", "Progress color button labels");
                    Require(dialog.SelectedProgressColor.IsEmpty && pick.Enabled && !reset.Enabled &&
                        swatch.BackColor.ToArgb() == ClockPalette.For(ClockTheme.Dark).Normal.ToArgb(),
                        "Default progress color state");
                    dialog.PreviewAppearance = (value, visible, selected, barColor) =>
                        previews.Add(Tuple.Create(value, visible, selected, barColor.ToArgb()));
                    dialog.StoreSettings = store.Save;
                    dialog.Shown += delegate
                    {
                        theme.SelectedIndex = theme.Items.IndexOf("피카츄");
                        Require(previews.Count == 1 && swatch.BackColor.ToArgb() == pikachuNormal,
                            "Swatch follows the theme while no custom color is set");

                        dialog.PickProgressColor = delegate(Color shown) { requested = shown; return null; };
                        Click(pick);
                        Require(requested.ToArgb() == pikachuNormal && previews.Count == 1 &&
                            dialog.SelectedProgressColor.IsEmpty && swatch.BackColor.ToArgb() == pikachuNormal,
                            "Cancelling the picker must change nothing and fire no preview");

                        dialog.PickProgressColor = delegate(Color shown) { requested = shown; return custom; };
                        Click(pick);
                        Require(requested.ToArgb() == pikachuNormal && previews.Count == 2 &&
                            dialog.SelectedProgressColor.ToArgb() == customArgb && swatch.BackColor.ToArgb() == customArgb &&
                            reset.Enabled &&
                            previews[1].Equals(Tuple.Create(0, true, ClockTheme.Pikachu, customArgb)),
                            "Picking a color must update the swatch and preview it");

                        theme.SelectedIndex = theme.Items.IndexOf("도라에몽");
                        Require(previews.Count == 3 && swatch.BackColor.ToArgb() == customArgb &&
                            previews[2].Equals(Tuple.Create(0, true, ClockTheme.Doraemon, customArgb)),
                            "A custom color must survive a theme change");
                        theme.SelectedIndex = theme.Items.IndexOf("피카츄");

                        showProgress.Checked = false;
                        Require(!pick.Enabled && !reset.Enabled, "Color buttons are disabled while the progress bar is hidden");
                        showProgress.Checked = true;
                        Require(pick.Enabled && reset.Enabled, "Color buttons return with the progress bar");
                        dialog.AcceptButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.OK, "Save did not close settings");
                }
                string[] lines = File.ReadAllLines(path);
                Require(lines.Length == 18 && lines[11] == "#123456", "Custom progress color must be saved as #RRGGBB");
                ClockSettings saved = store.Load();
                Require(saved.Theme == ClockTheme.Pikachu && saved.ProgressColor.ToArgb() == customArgb,
                    "Character theme and custom color must round trip");

                bool storeCalled = false;
                var secondPreviews = new List<Tuple<int, bool, ClockTheme, int>>();
                using (var dialog = new ClockSettingsDialog(saved, null))
                {
                    var theme = Find<ComboBox>(dialog, "Theme");
                    var showProgress = Find<CheckBox>(dialog, "ShowProgress");
                    var pick = Find<Button>(dialog, "ProgressColor");
                    var reset = Find<Button>(dialog, "ResetProgressColor");
                    var swatch = Find<Label>(dialog, "ProgressColorSwatch");
                    Require(dialog.SelectedTheme == ClockTheme.Pikachu && swatch.BackColor.ToArgb() == customArgb &&
                        dialog.SelectedProgressColor.ToArgb() == customArgb, "Reopening must show the saved color");
                    dialog.PreviewAppearance = (value, visible, selected, barColor) =>
                        secondPreviews.Add(Tuple.Create(value, visible, selected, barColor.ToArgb()));
                    dialog.StoreSettings = delegate { storeCalled = true; };
                    dialog.Shown += delegate
                    {
                        Require(pick.Enabled && reset.Enabled, "Saved custom color enables both buttons");
                        Click(reset);
                        Require(dialog.SelectedProgressColor.IsEmpty && swatch.BackColor.ToArgb() == pikachuNormal &&
                            !reset.Enabled && secondPreviews.Count == 1 &&
                            secondPreviews[0].Equals(Tuple.Create(0, true, ClockTheme.Pikachu, Color.Empty.ToArgb())),
                            "Reset must return to the theme color and preview it");
                        showProgress.Checked = false;
                        Require(!pick.Enabled && !reset.Enabled, "Buttons disabled while progress is hidden");
                        dialog.CancelButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.Cancel && !storeCalled, "Cancel must not store anything");
                }
                Require(store.Load().ProgressColor.ToArgb() == customArgb && File.ReadAllLines(path)[11] == "#123456",
                    "Cancel must keep the saved progress color");

                using (var dialog = new ClockSettingsDialog(saved, null))
                {
                    var reset = Find<Button>(dialog, "ResetProgressColor");
                    dialog.StoreSettings = store.Save;
                    dialog.Shown += delegate
                    {
                        Click(reset);
                        dialog.AcceptButton.PerformClick();
                    };
                    Require(dialog.ShowDialog() == DialogResult.OK, "Save after reset did not close settings");
                }
                Require(store.Load().ProgressColor.IsEmpty && File.ReadAllLines(path)[11] == "Theme" &&
                    store.Load().Theme == ClockTheme.Pikachu, "Reset then Save must store the theme default");
            }
            finally { File.Delete(path); }
        }

        private static Screen FirstSecondary()
        {
            return Screen.AllScreens.Where(screen => !screen.Primary)
                .OrderBy(screen => screen.Bounds.Left).ThenBy(screen => screen.Bounds.Top).FirstOrDefault();
        }

        private static void VerifyMonitorSelection()
        {
            Screen target = FirstSecondary() ?? Screen.PrimaryScreen;
            Taskbar selected = TaskbarDock.FindForDisplay(target.DeviceName).Single();
            Require(selected.Screen.DeviceName == target.DeviceName, "Selected monitor");
            Require(TaskbarDock.FindForDisplay("disconnected-monitor").Single().Screen.Primary,
                "Missing monitor should fall back to the primary screen");
        }

        private static void VerifyPinnedPlacement()
        {
            Screen screen = Screen.PrimaryScreen;
            Rectangle bar = new Rectangle(screen.Bounds.Left, screen.Bounds.Bottom - 28, screen.Bounds.Width, 28);
            var taskbar = new Taskbar(IntPtr.Zero, bar, 3, screen, false);
            var dock = new TaskbarDock();
            Size widget = new Size(235, 34);
            Rectangle pinned = dock.Place(taskbar, widget, 7, true);
            Require(bar.Contains(pinned) && pinned.Height == 26,
                "Missing task list and short bar must keep the widget inside the taskbar");
            Require(!bar.IntersectsWith(dock.Place(taskbar, widget, 7, false)),
                "Automatic placement must still fall back outside an unmeasured bar");
            Rectangle tray = new Rectangle(bar.Right - 210, bar.Top, 210, bar.Height);
            pinned = TaskbarDock.PinnedPlacement(bar, tray, Rectangle.Empty, pinned.Size, 7);
            Require(bar.Contains(pinned) && pinned.Right == tray.Left - 7, "Keep tray icons clear");
        }

        private static void VerifyColors()
        {
            int mint = Color.FromArgb(123, 232, 184).ToArgb();
            int amber = Color.FromArgb(255, 194, 134).ToArgb();
            int red = Color.FromArgb(255, 106, 112).ToArgb();
            using (var strip = new ClockStrip(1))
            using (var bitmap = new Bitmap(strip.Width, strip.Height))
            using (var reference = new Bitmap(strip.Width, strip.Height))
            {
                var cases = new[]
                {
                    Tuple.Create(TimeSpan.FromMinutes(31), mint),
                    Tuple.Create(TimeSpan.FromMinutes(30), amber),
                    Tuple.Create(TimeSpan.FromMinutes(10).Add(TimeSpan.FromTicks(1)), amber),
                    Tuple.Create(TimeSpan.FromMinutes(10), red),
                    Tuple.Create(TimeSpan.FromMilliseconds(1), red),
                    Tuple.Create(TimeSpan.Zero, mint)
                };
                foreach (DisplayMode mode in Enum.GetValues(typeof(DisplayMode)))
                {
                    foreach (var entry in cases)
                    {
                        strip.Display(new Countdown(entry.Item1, 0.75), mode);
                        strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                        Require(bitmap.GetPixel(20, 28).ToArgb() == entry.Item2, mode + " color at " + entry.Item1);
                    }
                }

                var longest = new Countdown(TimeSpan.FromDays(1) - TimeSpan.FromTicks(1), 0);
                strip.Display(longest, DisplayMode.Seconds);
                strip.DrawToBitmap(reference, strip.ClientRectangle);
                strip.Display(longest, DisplayMode.Binary);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                for (int x = 31; x < 83; x++)
                    for (int y = 4; y < 24; y++)
                        Require(bitmap.GetPixel(x, y) == reference.GetPixel(x, y), "Wide binary text overlaps the label");

                strip.SetAppearance(0, true, ClockTheme.Light);
                strip.Display(new Countdown(TimeSpan.FromMinutes(10), 0.75), DisplayMode.Clock);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                Require(bitmap.GetPixel(47, 4).ToArgb() == Color.FromArgb(246, 248, 251).ToArgb() &&
                    bitmap.GetPixel(20, 28).ToArgb() == Color.FromArgb(181, 30, 54).ToArgb(),
                    "Light theme must use a bright panel and dark red in the final ten minutes");
                strip.SetAppearance(0, true, ClockTheme.Dark);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                Require(bitmap.GetPixel(47, 4).ToArgb() == Color.FromArgb(26, 32, 43).ToArgb(),
                    "Switching back restores the dark panel");
            }
        }

        private static void VerifyFinishNotice()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            using (var notice = new FinishNotice(1, ClockTheme.Light, area))
            using (var watchdog = new Timer { Interval = 6000 })
            {
                bool painted = false;
                bool timedOut = false;
                notice.Shown += delegate
                {
                    using (var bitmap = new Bitmap(notice.Width, notice.Height))
                    {
                        notice.DrawToBitmap(bitmap, notice.ClientRectangle);
                        painted = bitmap.GetPixel(238, 58).ToArgb() == Color.FromArgb(246, 248, 251).ToArgb();
                    }
                };
                watchdog.Tick += delegate { timedOut = true; notice.Close(); };
                watchdog.Start();
                Require(area.Contains(notice.Bounds) && !notice.ShowInTaskbar, "Notice must fit above the taskbar");
                Application.Run(notice);
                Require(painted && !timedOut, "Notice did not render and dismiss itself");
            }
        }

        private static void VerifyAppearance()
        {
            using (var strip = new ClockStrip(1))
            using (var visible = new Bitmap(strip.Width, strip.Height))
            using (var hidden = new Bitmap(strip.Width, strip.Height))
            {
                strip.Display(new Countdown(TimeSpan.FromMinutes(10), 0.5), DisplayMode.Clock);
                strip.DrawToBitmap(visible, strip.ClientRectangle);
                Require(strip.Opacity == 1, "Default opacity");
                Require(visible.GetPixel(20, 28).ToArgb() == Color.FromArgb(255, 106, 112).ToArgb(), "Progress fill");
                Require(visible.GetPixel(210, 28).ToArgb() == Color.FromArgb(60, 72, 90).ToArgb(), "Progress rail");

                Size clientSize = strip.ClientSize;
                strip.SetAppearance(35, false);
                Require(Math.Abs(strip.Opacity - 0.65) < 0.0001 && strip.ClientSize == clientSize,
                    "Transparency should change opacity while preserving widget dimensions");
                strip.DrawToBitmap(hidden, strip.ClientRectangle);
                int background = Color.FromArgb(26, 32, 43).ToArgb();
                Require(hidden.GetPixel(20, 28).ToArgb() == background && hidden.GetPixel(210, 28).ToArgb() == background,
                    "Hiding progress should remove both the rail and fill");
                for (int x = 8; x < 226; x++)
                    for (int y = 4; y < 25; y++)
                        Require(hidden.GetPixel(x, y) == visible.GetPixel(x, y), "Hiding progress changed the clock content");

                strip.SetAppearance(ClockSettings.MaxTransparency, true);
                Require(Math.Abs(strip.Opacity - 0.30) < 0.0001, "Maximum transparency");
                strip.DrawToBitmap(hidden, strip.ClientRectangle);
                Require(hidden.GetPixel(20, 28) == visible.GetPixel(20, 28) &&
                    hidden.GetPixel(210, 28) == visible.GetPixel(210, 28), "Reenabling progress should restore the rail and fill");

                IntPtr handle = strip.Handle;
                strip.SetAppearance(54, true);
                uint colorKey, flags;
                byte alpha;
                Require(GetLayeredWindowAttributes(handle, out colorKey, out alpha, out flags),
                    "A partially transparent strip should have layered window attributes");
                const uint useColorKey = 1, useAlpha = 2, magentaColorRef = 0x00ff00ff;
                Require(flags == (useColorKey | useAlpha) && colorKey == magentaColorRef && Math.Abs(alpha - 117) <= 1,
                    "The native window should use both magenta corner clipping and 46 percent opacity");
            }
        }

        private static void VerifyFinishReminder()
        {
            Schedule dayShift = Schedule.Default;
            var deadline = new DateTime(2026, 11, 20, 18, 0, 0);
            TimeSpan Leave = TimeSpan.FromMinutes(30);
            var reminder = new FinishReminder(deadline.AddMinutes(-5));
            Require(!reminder.ShouldNotify(dayShift, deadline.AddTicks(-1), Leave), "Reminder fired before the deadline");
            Require(reminder.ShouldNotify(dayShift, deadline, Leave), "Reminder did not fire at the deadline");
            Require(!reminder.ShouldNotify(dayShift, deadline, Leave), "Reminder repeated at the same instant");
            Require(!reminder.ShouldNotify(dayShift, deadline.AddSeconds(1), Leave), "Reminder repeated after the deadline");
            Require(!reminder.ShouldNotify(dayShift, deadline.AddMinutes(-2), Leave), "Reminder fired on clock rollback");
            Require(!reminder.ShouldNotify(dayShift, deadline.AddSeconds(2), Leave), "Reminder repeated after crossing the same deadline again");

            var startedAtDeadline = new FinishReminder(deadline);
            Require(!startedAtDeadline.ShouldNotify(dayShift, deadline.AddSeconds(10), Leave), "A launch at the deadline fired a reminder");
            var startedLate = new FinishReminder(deadline.AddSeconds(10));
            Require(!startedLate.ShouldNotify(dayShift, deadline.AddSeconds(20), Leave), "A late launch fired a reminder");

            var resumedInTime = new FinishReminder(deadline.AddMinutes(-5));
            Require(resumedInTime.ShouldNotify(dayShift, deadline.AddMinutes(30), Leave), "Reminder did not fire at the 30-minute grace boundary");
            var resumedTooLate = new FinishReminder(deadline.AddMinutes(-5));
            Require(!resumedTooLate.ShouldNotify(dayShift, deadline.AddMinutes(30).AddTicks(1), Leave), "Reminder fired after the grace period");

            var reset = new FinishReminder(deadline.AddMinutes(-5));
            reset.Reset(deadline.AddSeconds(10));
            Require(!reset.ShouldNotify(dayShift, deadline.AddSeconds(20), Leave), "Reset caused a reminder for a past deadline");
            var nextDeadline = deadline.AddDays(1);
            Require(!reminder.ShouldNotify(dayShift, nextDeadline.AddMinutes(-1), Leave), "Reminder fired before the next workday finished");
            Require(reminder.ShouldNotify(dayShift, nextDeadline, Leave), "A prior workday's reminder blocked the next workday");

            var nightShift = new Schedule(TimeSpan.FromHours(22), TimeSpan.Zero);
            var midnight = deadline.Date.AddDays(1);
            var overnight = new FinishReminder(midnight.AddTicks(-1));
            Require(overnight.ShouldNotify(nightShift, midnight.AddSeconds(10), Leave), "Overnight reminder missed the deadline across midnight");
            Require(!overnight.ShouldNotify(nightShift, midnight.AddSeconds(20), Leave), "Overnight reminder repeated");

            var lateDayShift = new Schedule(TimeSpan.FromHours(9), new TimeSpan(23, 30, 0));
            var nextDate = new FinishReminder(midnight.AddMinutes(-30).AddSeconds(-1));
            Require(nextDate.ShouldNotify(lateDayShift, midnight, Leave), "Reminder lost a deadline exactly 30 minutes before midnight");

            var longNightShift = new Schedule(TimeSpan.FromHours(18), new TimeSpan(17, 30, 0));
            var nextShift = new FinishReminder(deadline.AddMinutes(-30).AddSeconds(-1));
            Require(nextShift.ShouldNotify(longNightShift, deadline, Leave), "Reminder lost a deadline exactly 30 minutes before the next shift");
        }

        private static void VerifyPowerResume()
        {
            using (var strip = new ClockStrip(1f))
            {
                IntPtr handle = strip.Handle;
                int resumes = 0;
                strip.PowerResumed += delegate { resumes++; };
                SendMessage(handle, 0x0218, new IntPtr(0x04), IntPtr.Zero);
                Require(resumes == 0, "Suspend triggered display recovery");
                SendMessage(handle, 0x0218, new IntPtr(0x12), IntPtr.Zero);
                Require(resumes == 1, "Automatic resume did not trigger display recovery");
                SendMessage(handle, 0x0218, new IntPtr(0x07), IntPtr.Zero);
                Require(resumes == 2, "User resume did not trigger display recovery");
            }
        }

        private static void VerifyPayEstimate()
        {
            const long salary = 50400000;
            var dayShift = Schedule.Default;
            var workday = new DateTime(2026, 11, 23);
            Require(PayEstimate.At(salary, workday, dayShift.At(workday.AddHours(8)).Progress) == 0, "Before work");
            Require(PayEstimate.At(salary, workday, dayShift.At(workday.AddHours(13.5)).Progress) == 100000, "Half day");
            Require(PayEstimate.At(salary, workday, dayShift.At(workday.AddHours(18)).Progress) == 200000, "November weekdays");
            Require(PayEstimate.At(salary, new DateTime(2027, 2, 1), 1) == 210000, "Different month");
            Require(PayEstimate.At(salary, workday.AddDays(-1), 1) == 0, "Sunday");
            var overnight = new Schedule(TimeSpan.FromHours(22), TimeSpan.FromHours(6));
            Require(overnight.WorkDateAt(new DateTime(2026, 5, 1, 2, 0, 0)) == new DateTime(2026, 4, 30),
                "An overnight shift should use its starting date");
        }

        private static void VerifyReleaseCheck()
        {
            const string sha = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
            string metadata = "{\"tag_name\":\"v1.2.0\",\"body\":\"- 새로운 기능\\n- 오류 수정\",\"assets\":[{\"name\":\"OffClock.zip\",\"digest\":\"sha256:" + sha + "\"}]}";
            var update = ReleaseUpdate.FromJson(metadata, new Version(1, 1, 0, 0));
            Require(update != null && update.Version == new Version(1, 2, 0, 0) && update.Digest == sha,
                "A newer release must match the package and include a digest");
            Require(update.Notes == "- 새로운 기능\n- 오류 수정", "A new release preserves its GitHub notes");
            using (var dialog = new UpdateDialog(true))
            {
                var notes = (TextBox)dialog.Controls["ReleaseNotes"];
                string bundled = ReleaseUpdate.InstalledNotes();
                Require(!string.IsNullOrWhiteSpace(bundled) && notes.ReadOnly && notes.Multiline &&
                    notes.Text == NormalizeLines(bundled), "Show bundled release notes after installing");
            }
            Require(ReleaseUpdate.FromJson(metadata, new Version(1, 2, 0, 0)) == null, "Do not reinstall the same version");
            Require(ReleaseUpdate.FromJson(metadata.Replace("v1.2.0", "v1.0.0"), new Version(1, 1, 0, 0)) == null,
                "Do not downgrade");
            try
            {
                ReleaseUpdate.FromJson(metadata.Replace(sha, "invalid"), new Version(1, 1, 0, 0));
                throw new InvalidOperationException("Accepted an invalid update digest");
            }
            catch (InvalidDataException) { }
        }

        private static void VerifyUpdateFailure(string folder)
        {
            string root = Path.Combine(folder, "failure-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, "update-failed.txt");
            string nested = Path.Combine(Path.Combine(Path.Combine(root, "a"), "b"), "update-failed.txt");
            var version = new Version(1, 3, 0, 0);
            try
            {
                Require(UpdateFailure.Load(path) == null, "A missing record must load as null");
                UpdateFailure.Clear(path);

                UpdateFailure.Record(path, version, "다운로드 실패");
                UpdateFailure loaded = UpdateFailure.Load(path);
                Require(loaded != null && loaded.Version == version && loaded.Reason == "다운로드 실패",
                    "Single-line failure must round trip");

                string multiLine = "첫 줄" + Environment.NewLine + "둘째 줄" + Environment.NewLine + "셋째 줄";
                UpdateFailure.Record(path, new Version(1, 4, 0, 0), multiLine);
                loaded = UpdateFailure.Load(path);
                Require(loaded != null && loaded.Version == new Version(1, 4, 0, 0) && loaded.Reason == multiLine,
                    "A newer record must overwrite the older one and keep a multi-line reason");

                UpdateFailure.Record(path, version, null);
                loaded = UpdateFailure.Load(path);
                Require(loaded != null && loaded.Version == version && loaded.Reason == "", "A null reason must load as empty");

                Require(loaded.IsFor(new Version(1, 3, 0, 0)) && !loaded.IsFor(new Version(1, 3, 1, 0)) &&
                    !loaded.IsFor(new Version(1, 4, 0, 0)) && !loaded.IsFor(new Version(1, 2, 0, 0)),
                    "A failure must only match its own version");

                File.WriteAllText(path, "abc" + Environment.NewLine + "reason");
                Require(UpdateFailure.Load(path) == null, "A garbage version line must load as null");
                File.WriteAllText(path, "");
                Require(UpdateFailure.Load(path) == null, "An empty record must load as null");

                UpdateFailure.Record(nested, version, "중첩 폴더");
                loaded = UpdateFailure.Load(nested);
                Require(loaded != null && loaded.Version == version && loaded.Reason == "중첩 폴더",
                    "Record must create missing folders");

                UpdateFailure.Record(path, version, "삭제 대상");
                UpdateFailure.Clear(path);
                Require(!File.Exists(path) && UpdateFailure.Load(path) == null, "Clear must remove the record");
                UpdateFailure.Clear(path);
                UpdateFailure.Clear(Path.Combine(Path.Combine(root, "missing-folder"), "update-failed.txt"));

                UpdateFailure.Record(path, version, "서버 오류" + Environment.NewLine + "세부 내용");
                UpdateFailure failure = UpdateFailure.Load(path);
                Require(failure != null, "The dialog failure must load from a recorded file");
                using (var dialog = new UpdateDialog(failure))
                {
                    var status = (Label)dialog.Controls["Status"];
                    var notes = (TextBox)dialog.Controls["ReleaseNotes"];
                    Require(dialog.Text == "퇴근시계 업데이트 실패", "Failure dialog title");
                    Require(status.Text.Contains("v1.3.0") && status.Text.Contains("설치하지 못했습니다"),
                        "Failure dialog must name the version and the failure");
                    Require(notes.ReadOnly && notes.Multiline && notes.Text.Contains("서버 오류") &&
                        notes.Text.Contains("세부 내용") && notes.Text.Contains("업데이트 확인"),
                        "Failure dialog must show the reason and how to retry");
                    var buttons = dialog.Controls.OfType<Button>().ToList();
                    Require(buttons.All(button => button.Text != "지금 설치") && buttons.Any(button => button.Text == "닫기"),
                        "Failure dialog must offer only close");
                }
                using (var dialog = new UpdateDialog(true))
                    Require(dialog.Controls["Status"] is Label, "Every update dialog mode must name its status label");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static TimeSpan T(int hour, int minute)
        {
            return new TimeSpan(hour, minute, 0);
        }

        private static bool ThrowsArgument(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return true; }
            return false;
        }

        private static void CheckAt(string name, Schedule schedule, DateTime now, CountdownTarget target,
            TimeSpan remaining, double progress)
        {
            Countdown countdown = schedule.At(now);
            Require(countdown.Target == target && countdown.Remaining == remaining &&
                Math.Abs(countdown.Progress - progress) < 0.0001 &&
                countdown.Finished == (target == CountdownTarget.Leave && remaining == TimeSpan.Zero),
                name + " (target " + countdown.Target + ", remaining " + countdown.Remaining + ", progress " + countdown.Progress + ")");
        }

        private static void RequireLunch(LunchBreak lunch, bool enabled, TimeSpan start, TimeSpan end, string scenario)
        {
            Require(lunch != null && lunch.Enabled == enabled && lunch.Start == start && lunch.End == end, scenario);
        }

        private static void VerifyLunchBreak()
        {
            LunchBreak standard = LunchBreak.Default;
            RequireLunch(standard, false, T(12, 0), T(13, 0), "Default lunch is disabled 12:00-13:00");
            Require(standard.Format() == "Off 12:00-13:00", "Default lunch format");
            Require(new LunchBreak(true, T(11, 30), T(12, 45)).Format() == "On 11:30-12:45", "Enabled lunch format");
            Require(new LunchBreak(false, T(9, 5), T(10, 0)).Format() == "Off 09:05-10:00", "Disabled lunch format pads HH:mm");
            RequireLunch(LunchBreak.Parse("On 11:30-12:45"), true, T(11, 30), T(12, 45), "Parse an enabled lunch");
            RequireLunch(LunchBreak.Parse("Off 09:05-10:00"), false, T(9, 5), T(10, 0), "Parse a disabled lunch");
            RequireLunch(LunchBreak.Parse(new LunchBreak(true, T(2, 0), T(2, 30)).Format()), true, T(2, 0), T(2, 30),
                "Format then Parse round trip");
            Require(standard.Length == TimeSpan.FromHours(1) && new LunchBreak(true, T(11, 30), T(12, 45)).Length == T(1, 15) &&
                new LunchBreak(true, T(23, 30), T(0, 30)).Length == TimeSpan.FromHours(1), "Lunch length wraps across midnight");
            foreach (string bad in new[] { null, "", "garbage", "On 12:00", "12:00-13:00", "On 25:00-26:00", "On 12:00-13:99", "On 12:00-13:00 extra", "Maybe 12:00-13:00" })
                RequireLunch(LunchBreak.Parse(bad), false, T(12, 0), T(13, 0), "Invalid lunch text must parse as Default: " + (bad ?? "null"));

            // Schedule constructor validation
            var lunchNoon = new LunchBreak(true, T(12, 0), T(13, 0));
            var day = new Schedule(T(9, 0), T(18, 0), lunchNoon);
            Require(day.Lunch.Enabled && day.Lunch.Start == T(12, 0) && day.Lunch.End == T(13, 0), "Schedule keeps its lunch");
            RequireLunch(new Schedule(T(9, 0), T(18, 0)).Lunch, false, T(12, 0), T(13, 0), "Schedule without lunch uses Default");
            RequireLunch(new Schedule(T(9, 0), T(18, 0), null).Lunch, false, T(12, 0), T(13, 0), "Null lunch uses Default");
            RequireLunch(Schedule.Default.Lunch, false, T(12, 0), T(13, 0), "Schedule.Default has the default lunch");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(12, 0))); }),
                "Zero-length lunch must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(8, 0), T(9, 30))); }),
                "Lunch starting before the shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(17, 30), T(18, 30))); }),
                "Lunch ending after the shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(19, 0), T(20, 0))); }),
                "Lunch after the shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(13, 0), T(12, 0))); }),
                "Lunch wrapping past the shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(9, 0), T(18, 0))); }),
                "Lunch as long as the whole shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(10, 0), T(19, 0))); }),
                "Lunch crossing the shift end must throw");
            var night = new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(2, 0), T(2, 30)));
            Require(night.Lunch.Enabled, "Lunch after midnight inside an overnight shift is valid");
            Require(new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(23, 30), T(0, 30))).Lunch.Enabled,
                "Lunch across midnight inside an overnight shift is valid");
            Require(ThrowsArgument(delegate { new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(7, 0), T(8, 0))); }),
                "Lunch outside an overnight shift must throw");
            Require(ThrowsArgument(delegate { new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(21, 30), T(22, 30))); }),
                "Lunch starting before an overnight shift must throw");
            Require(!ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(false, T(7, 0), T(8, 0))); }) &&
                !ThrowsArgument(delegate { new Schedule(T(9, 0), T(18, 0), new LunchBreak(false, T(12, 0), T(12, 0))); }) &&
                !ThrowsArgument(delegate { new Schedule(T(22, 0), T(6, 0), new LunchBreak(false, T(7, 0), T(8, 0))); }),
                "A disabled lunch never throws");

            // CountdownTarget and stages
            Require((int)CountdownTarget.Leave == 0 && (int)CountdownTarget.DayOff == 3 &&
                Enum.GetValues(typeof(CountdownTarget)).Length == 4, "CountdownTarget order");
            Require(new Countdown(TimeSpan.FromHours(1), 0.5).Target == CountdownTarget.Leave, "Default target is Leave");
            Require(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.Lunch).Target == CountdownTarget.Lunch, "Lunch target");
            Require(new Countdown(TimeSpan.Zero, 1).Finished && new Countdown(TimeSpan.Zero, 1, CountdownTarget.Leave).Finished,
                "Leave with nothing left is finished");
            Require(!new Countdown(TimeSpan.Zero, 0.5, CountdownTarget.Lunch).Finished &&
                !new Countdown(TimeSpan.Zero, 0.5, CountdownTarget.LunchEnd).Finished,
                "Only the Leave target can be finished");
            Require(!new Countdown(TimeSpan.FromMinutes(1), 0.5, CountdownTarget.Leave).Finished, "Time left is not finished");
            Require(new Countdown(TimeSpan.FromMinutes(31), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Running &&
                new Countdown(TimeSpan.FromMinutes(30), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Soon &&
                new Countdown(TimeSpan.FromMinutes(11), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Soon &&
                new Countdown(TimeSpan.FromMinutes(10), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Soon &&
                new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Soon &&
                new Countdown(TimeSpan.FromSeconds(1), 0.5, CountdownTarget.Lunch).Stage == CountdownStage.Soon,
                "A Lunch target never becomes Urgent");
            foreach (CountdownTarget kept in new[] { CountdownTarget.Leave, CountdownTarget.LunchEnd })
                Require(new Countdown(TimeSpan.FromMinutes(31), 0.5, kept).Stage == CountdownStage.Running &&
                    new Countdown(TimeSpan.FromMinutes(30), 0.5, kept).Stage == CountdownStage.Soon &&
                    new Countdown(TimeSpan.FromMinutes(11), 0.5, kept).Stage == CountdownStage.Soon &&
                    new Countdown(TimeSpan.FromMinutes(10), 0.5, kept).Stage == CountdownStage.Urgent &&
                    new Countdown(TimeSpan.FromMinutes(5), 0.5, kept).Stage == CountdownStage.Urgent,
                    kept + " target keeps the existing stage thresholds");
            Require(new Countdown(TimeSpan.Zero, 1, CountdownTarget.Leave).Stage == CountdownStage.Finished, "Finished stage");

            // Schedule.At with a daytime lunch
            foreach (DateTime date in new[] { new DateTime(2026, 11, 20), new DateTime(2026, 11, 21), new DateTime(2027, 2, 28) })
            {
                string day0 = date.ToString("yyyy-MM-dd") + " ";
                CheckAt(day0 + "08:00", day, date.AddHours(8), CountdownTarget.Lunch, TimeSpan.FromHours(4), 0);
                CheckAt(day0 + "09:00", day, date.AddHours(9), CountdownTarget.Lunch, TimeSpan.FromHours(3), 0);
                CheckAt(day0 + "10:30", day, date.AddHours(10.5), CountdownTarget.Lunch, TimeSpan.FromMinutes(90), 1.5 / 8);
                CheckAt(day0 + "12:00", day, date.AddHours(12), CountdownTarget.LunchEnd, TimeSpan.FromHours(1), 3.0 / 8);
                CheckAt(day0 + "12:30", day, date.AddHours(12.5), CountdownTarget.LunchEnd, TimeSpan.FromMinutes(30), 3.0 / 8);
                CheckAt(day0 + "13:00", day, date.AddHours(13), CountdownTarget.Leave, TimeSpan.FromHours(5), 3.0 / 8);
                CheckAt(day0 + "15:00", day, date.AddHours(15), CountdownTarget.Leave, TimeSpan.FromHours(3), 5.0 / 8);
                CheckAt(day0 + "18:00", day, date.AddHours(18), CountdownTarget.Leave, TimeSpan.Zero, 1);
                CheckAt(day0 + "20:00", day, date.AddHours(20), CountdownTarget.Leave, TimeSpan.Zero, 1);
            }

            // Overnight lunch
            var d = new DateTime(2026, 11, 20);
            CheckAt("Overnight 23:00", night, d.AddHours(23), CountdownTarget.Lunch, TimeSpan.FromHours(3), 1.0 / 7.5);
            CheckAt("Overnight 02:15 next day", night, d.AddDays(1).AddMinutes(135), CountdownTarget.LunchEnd,
                TimeSpan.FromMinutes(15), 4.0 / 7.5);
            CheckAt("Overnight 03:00 next day", night, d.AddDays(1).AddHours(3), CountdownTarget.Leave, TimeSpan.FromHours(3), 4.5 / 7.5);
            CheckAt("Overnight 06:00 next day", night, d.AddDays(1).AddHours(6), CountdownTarget.Leave, TimeSpan.Zero, 1);

            // Disabled or absent lunch changes nothing
            var disabled = new Schedule(T(9, 0), T(18, 0), new LunchBreak(false, T(12, 0), T(13, 0)));
            foreach (Schedule plain in new[] { disabled, new Schedule(T(9, 0), T(18, 0)) })
            {
                CheckAt("No lunch 08:00", plain, d.AddHours(8), CountdownTarget.Leave, TimeSpan.FromHours(10), 0);
                CheckAt("No lunch 12:30", plain, d.AddHours(12.5), CountdownTarget.Leave, TimeSpan.FromHours(5.5), 3.5 / 9);
                CheckAt("No lunch 14:00", plain, d.AddHours(14), CountdownTarget.Leave, TimeSpan.FromHours(4), 5.0 / 9);
                CheckAt("No lunch 18:00", plain, d.AddHours(18), CountdownTarget.Leave, TimeSpan.Zero, 1);
            }

            // Pay follows progress, which pauses during lunch
            const long salary = 50400000;
            var workday = new DateTime(2026, 11, 23);
            Require(PayEstimate.At(salary, workday, day.At(workday.AddHours(14)).Progress) == 100000, "Pay at 14:00 with lunch");
            Require(PayEstimate.At(salary, workday, day.At(workday.AddHours(12.5)).Progress) == 75000, "Pay pauses during lunch");
            Require(PayEstimate.At(salary, workday, day.At(workday.AddHours(18)).Progress) == 200000, "Full pay at the end with lunch");
        }

        private static void VerifyLunchSettings(string folder)
        {
            string path = Path.Combine(folder, "lunch-" + Guid.NewGuid().ToString("N") + ".txt");
            var store = new SettingsFile(path);
            try
            {
                var lunch = new LunchBreak(true, T(11, 30), T(12, 30));
                var original = new ClockSettings(new Schedule(T(9, 0), T(18, 0), lunch), DisplayMode.Minutes, "lunch-monitor");
                store.Save(original);
                string[] lines = File.ReadAllLines(path);
                Require(lines.Length == 18 && lines[0] == "09:00" && lines[1] == "18:00" && lines[2] == "Minutes" &&
                    lines[3] == "lunch-monitor" && lines[12] == "On 11:30-12:30", "Lunch must be saved on line 12");
                ClockSettings loaded = store.Load();
                RequireLunch(loaded.Schedule.Lunch, true, T(11, 30), T(12, 30), "Saved lunch must round trip");
                RequireSameExceptColor(loaded, original, "Lunch round trip");

                File.WriteAllLines(path, lines.Take(12));
                ClockSettings oldFile = store.Load();
                RequireLunch(oldFile.Schedule.Lunch, false, T(12, 0), T(13, 0), "A twelve-line file loads the default lunch");
                RequireSameExceptColor(oldFile, original, "Twelve-line settings");

                File.WriteAllLines(path, new[] { "09:20", "18:30" });
                RequireLunch(store.Load().Schedule.Lunch, false, T(12, 0), T(13, 0), "A legacy file loads the default lunch");

                string[] broken = (string[])lines.Clone();
                broken[12] = "garbage";
                File.WriteAllLines(path, broken);
                ClockSettings invalid = store.Load();
                RequireLunch(invalid.Schedule.Lunch, false, T(12, 0), T(13, 0), "Invalid lunch text loads the default lunch");
                RequireSameExceptColor(invalid, original, "Invalid lunch text");

                broken[12] = "On 07:00-08:00";
                File.WriteAllLines(path, broken);
                ClockSettings outside = store.Load();
                RequireLunch(outside.Schedule.Lunch, false, T(7, 0), T(8, 0),
                    "A stored lunch outside the shift loads disabled with its times");
                RequireSameExceptColor(outside, original, "Lunch outside the shift");

                broken[12] = "On 12:00-12:00";
                File.WriteAllLines(path, broken);
                ClockSettings empty = store.Load();
                Require(!empty.Schedule.Lunch.Enabled && empty.Schedule.Start == T(9, 0), "A zero-length stored lunch loads disabled");

                var overnight = new ClockSettings(new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(2, 0), T(2, 30))), DisplayMode.Clock);
                store.Save(overnight);
                RequireLunch(store.Load().Schedule.Lunch, true, T(2, 0), T(2, 30), "An overnight lunch must round trip");

                store.Save(ClockSettings.Default);
                string[] defaults = File.ReadAllLines(path);
                Require(defaults.Length == 18 && defaults[12] == "Off 12:00-13:00", "Default settings write the default lunch");
            }
            finally { File.Delete(path); }
        }

        private static ClockSettings LunchSettings(bool enabled, TimeSpan start, TimeSpan end)
        {
            return new ClockSettings(new Schedule(T(9, 0), T(18, 0), new LunchBreak(enabled, start, end)), DisplayMode.Clock);
        }

        private static void VerifyLunchDialog()
        {
            int storeCalls = 0;
            ClockSettings stored = null;
            DialogResult firstResult;
            bool pickersFollowCheck = false, pickersFollowUncheck = false, stayedOpen = false;
            int callsAfterInvalid = -1;
            string feedbackAfterInvalid = "";
            using (var dialog = new ClockSettingsDialog(ClockSettings.Default, null))
            {
                var enabled = Find<CheckBox>(dialog, "LunchEnabled");
                var lunchStart = Find<DateTimePicker>(dialog, "LunchStart");
                var lunchEnd = Find<DateTimePicker>(dialog, "LunchEnd");
                var feedback = Find<Label>(dialog, "Feedback");
                Require(enabled.Text == "점심시간" && !enabled.Checked && !lunchStart.Enabled && !lunchEnd.Enabled &&
                    lunchStart.Value.TimeOfDay == T(12, 0) && lunchEnd.Value.TimeOfDay == T(13, 0),
                    "Default dialog shows a disabled lunch 12:00-13:00");
                dialog.StoreSettings = delegate(ClockSettings settings) { storeCalls++; stored = settings; };
                dialog.Shown += delegate
                {
                    enabled.Checked = true;
                    pickersFollowCheck = lunchStart.Enabled && lunchEnd.Enabled;
                    lunchStart.Value = DateTime.Today.Add(T(7, 0));
                    lunchEnd.Value = DateTime.Today.Add(T(8, 0));
                    dialog.AcceptButton.PerformClick();
                    stayedOpen = dialog.DialogResult == DialogResult.None;
                    callsAfterInvalid = storeCalls;
                    feedbackAfterInvalid = feedback.Text;
                    enabled.Checked = false;
                    pickersFollowUncheck = !lunchStart.Enabled && !lunchEnd.Enabled;
                    enabled.Checked = true;
                    lunchStart.Value = DateTime.Today.Add(T(11, 30));
                    lunchEnd.Value = DateTime.Today.Add(T(12, 30));
                    dialog.AcceptButton.PerformClick();
                };
                firstResult = dialog.ShowDialog();
            }
            Require(pickersFollowCheck && pickersFollowUncheck, "Lunch pickers are enabled only while the checkbox is checked");
            Require(stayedOpen && callsAfterInvalid == 0, "An out-of-shift lunch must keep the dialog open and not store");
            Require(feedbackAfterInvalid.Contains("점심"), "An out-of-shift lunch must explain itself in the feedback label");
            Require(firstResult == DialogResult.OK && storeCalls == 1 && stored != null, "A valid lunch must be stored once");
            RequireLunch(stored.Schedule.Lunch, true, T(11, 30), T(12, 30), "Saved lunch values");

            ClockSettings second = null;
            bool reopened = false, reopenedPickersOff = false;
            DialogResult secondResult;
            using (var dialog = new ClockSettingsDialog(stored, null))
            {
                var enabled = Find<CheckBox>(dialog, "LunchEnabled");
                var lunchStart = Find<DateTimePicker>(dialog, "LunchStart");
                var lunchEnd = Find<DateTimePicker>(dialog, "LunchEnd");
                reopened = enabled.Checked && lunchStart.Enabled && lunchEnd.Enabled &&
                    lunchStart.Value.TimeOfDay == T(11, 30) && lunchEnd.Value.TimeOfDay == T(12, 30);
                dialog.StoreSettings = delegate(ClockSettings settings) { second = settings; };
                dialog.Shown += delegate
                {
                    enabled.Checked = false;
                    reopenedPickersOff = !lunchStart.Enabled && !lunchEnd.Enabled;
                    dialog.AcceptButton.PerformClick();
                };
                secondResult = dialog.ShowDialog();
            }
            Require(reopened, "Reopening must show the saved lunch");
            Require(secondResult == DialogResult.OK && second != null && reopenedPickersOff, "Unchecked lunch must save");
            RequireLunch(second.Schedule.Lunch, false, T(11, 30), T(12, 30), "An unchecked lunch keeps its picker times");

            ClockSettings third = null;
            DialogResult thirdResult;
            using (var dialog = new ClockSettingsDialog(ClockSettings.Default, null))
            {
                var lunchStart = Find<DateTimePicker>(dialog, "LunchStart");
                var lunchEnd = Find<DateTimePicker>(dialog, "LunchEnd");
                dialog.StoreSettings = delegate(ClockSettings settings) { third = settings; };
                dialog.Shown += delegate
                {
                    lunchStart.Value = DateTime.Today.Add(T(7, 0));
                    lunchEnd.Value = DateTime.Today.Add(T(8, 0));
                    dialog.AcceptButton.PerformClick();
                };
                thirdResult = dialog.ShowDialog();
            }
            Require(thirdResult == DialogResult.OK && third != null, "A disabled lunch outside the shift must not block saving");
            RequireLunch(third.Schedule.Lunch, false, T(7, 0), T(8, 0), "A disabled lunch keeps its times");

            ClockSettings fourth = null;
            DialogResult fourthResult;
            bool disabledShown = false;
            using (var dialog = new ClockSettingsDialog(LunchSettings(false, T(10, 0), T(10, 45)), null))
            {
                var enabled = Find<CheckBox>(dialog, "LunchEnabled");
                var lunchStart = Find<DateTimePicker>(dialog, "LunchStart");
                var lunchEnd = Find<DateTimePicker>(dialog, "LunchEnd");
                disabledShown = !enabled.Checked && !lunchStart.Enabled && !lunchEnd.Enabled &&
                    lunchStart.Value.TimeOfDay == T(10, 0) && lunchEnd.Value.TimeOfDay == T(10, 45);
                dialog.StoreSettings = delegate(ClockSettings settings) { fourth = settings; };
                dialog.Shown += delegate { dialog.AcceptButton.PerformClick(); };
                fourthResult = dialog.ShowDialog();
            }
            Require(disabledShown, "A disabled saved lunch must show its times with unchecked, disabled controls");
            Require(fourthResult == DialogResult.OK && fourth != null, "Save with an untouched disabled lunch");
            RequireLunch(fourth.Schedule.Lunch, false, T(10, 0), T(10, 45), "An untouched disabled lunch is kept");
        }

        private static void VerifyLunchReminder()
        {
            TimeSpan noon = T(12, 0);
            TimeSpan hour = TimeSpan.FromHours(1);
            var day = new DateTime(2026, 11, 20);
            DateTime at = day.Add(noon);
            var reminder = new FinishReminder(at.AddMinutes(-5));
            Require(!reminder.ShouldNotify(noon, at.AddTicks(-1), hour), "Time reminder fired before the time");
            Require(reminder.ShouldNotify(noon, at, hour), "Time reminder did not fire at the time");
            Require(!reminder.ShouldNotify(noon, at, hour), "Time reminder repeated at the same instant");
            Require(!reminder.ShouldNotify(noon, at.AddSeconds(1), hour), "Time reminder repeated after the time");
            Require(!reminder.ShouldNotify(noon, at.AddMinutes(-2), hour), "Time reminder fired on clock rollback");
            Require(!reminder.ShouldNotify(noon, at.AddSeconds(2), hour), "Time reminder repeated after crossing the same time again");
            Require(!reminder.ShouldNotify(noon, at.AddDays(1).AddMinutes(-1), hour), "Time reminder fired before the next day's time");
            Require(reminder.ShouldNotify(noon, at.AddDays(1), hour), "Time reminder did not fire again on the next day");

            var startedAtTime = new FinishReminder(at);
            Require(!startedAtTime.ShouldNotify(noon, at.AddSeconds(10), hour), "A launch at the time fired a time reminder");
            var startedLate = new FinishReminder(at.AddSeconds(10));
            Require(!startedLate.ShouldNotify(noon, at.AddSeconds(20), hour), "A late launch fired a time reminder");
            var resumedInTime = new FinishReminder(at.AddMinutes(-5));
            Require(resumedInTime.ShouldNotify(noon, at + hour, hour), "Time reminder missed the lunch-length grace boundary");
            var resumedTooLate = new FinishReminder(at.AddMinutes(-5));
            Require(!resumedTooLate.ShouldNotify(noon, at + hour + TimeSpan.FromTicks(1), hour), "Time reminder fired after the grace period");
            var reset = new FinishReminder(at.AddMinutes(-5));
            reset.Reset(at.AddSeconds(10));
            Require(!reset.ShouldNotify(noon, at.AddSeconds(20), hour), "Reset caused a time reminder for a past time");

            DateTime midnight = day.AddDays(1);
            var overMidnight = new FinishReminder(midnight.AddTicks(-1));
            Require(overMidnight.ShouldNotify(TimeSpan.Zero, midnight.AddSeconds(10), hour), "Midnight time reminder missed");
            Require(!overMidnight.ShouldNotify(TimeSpan.Zero, midnight.AddSeconds(20), hour), "Midnight time reminder repeated");
            var lateTime = new FinishReminder(midnight.AddHours(-1).AddSeconds(-1));
            Require(lateTime.ShouldNotify(T(23, 0), midnight, hour), "Time reminder lost a time exactly one hour before midnight");

            // The schedule overload keeps working next to the time overload
            var viaSchedule = new FinishReminder(at.AddMinutes(-5));
            Require(viaSchedule.ShouldNotify(new Schedule(T(9, 0), T(12, 0)), at, hour), "Schedule overload still fires at the shift end");

            TimeSpan five = TimeSpan.FromMinutes(5);
            var shortInTime = new FinishReminder(at.AddMinutes(-5));
            Require(shortInTime.ShouldNotify(noon, at + five, five) && shortInTime.LastDeadline == at,
                "A five-minute notice must fire at its boundary and report its deadline");
            var shortTooLate = new FinishReminder(at.AddMinutes(-5));
            Require(!shortTooLate.ShouldNotify(noon, at + five + TimeSpan.FromTicks(1), five),
                "A five-minute notice fired after its validity");
        }

        private static void VerifyLunchNotice()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            using (var notice = new FinishNotice(1, ClockTheme.Light, area))
                Require(notice.Text == "퇴근 시간이에요", "Default notice title");
            using (var notice = new FinishNotice(1, ClockTheme.Light, area, "점심시간이에요", "점심시간이 되었습니다."))
                Require(notice.Text == "점심시간이에요", "Notice must use the given title");
            using (var notice = new FinishNotice(1.5f, ClockTheme.Dark, area, "점심 끝", "다시 시작해요."))
                Require(notice.Text == "점심 끝", "Notice title with a scaled dpi");
        }

        private static void RequireMilestone(MilestoneReminder reminder, Schedule schedule, DateTime now,
            Milestone expected, string scenario)
        {
            Milestone actual = reminder.Check(schedule, now);
            Require(actual == expected, scenario + " (expected " + expected + ", got " + actual + ")");
        }

        private static void VerifyMilestones()
        {
            var d = new DateTime(2026, 11, 20);
            var day = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(13, 0)));

            var all = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(all, day, d.Add(new TimeSpan(11, 59, 59)), Milestone.None, "Before the lunch start");
            RequireMilestone(all, day, d.Add(T(12, 0)), Milestone.LunchStarts, "At the lunch start");
            RequireMilestone(all, day, d.Add(new TimeSpan(12, 0, 1)), Milestone.None, "One second after the lunch start");
            RequireMilestone(all, day, d.Add(new TimeSpan(12, 54, 59)), Milestone.None, "Before five minutes to lunch end");
            RequireMilestone(all, day, d.Add(T(12, 55)), Milestone.LunchEnding, "Five minutes before the lunch end");
            RequireMilestone(all, day, d.Add(new TimeSpan(12, 55, 1)), Milestone.None, "LunchEnding must not repeat");
            RequireMilestone(all, day, d.Add(new TimeSpan(17, 59, 59)), Milestone.None, "Before leaving time");
            RequireMilestone(all, day, d.Add(T(18, 0)), Milestone.Leave, "At leaving time");
            RequireMilestone(all, day, d.Add(new TimeSpan(18, 0, 1)), Milestone.None, "Leave must not repeat");
            RequireMilestone(all, day, d.AddDays(1).Add(new TimeSpan(11, 59, 59)), Milestone.None, "Next day before the lunch start");
            RequireMilestone(all, day, d.AddDays(1).Add(T(12, 0)), Milestone.LunchStarts, "LunchStarts fires again the next day");
            RequireMilestone(all, day, d.AddDays(1).Add(T(12, 55)), Milestone.LunchEnding, "LunchEnding fires again the next day");
            RequireMilestone(all, day, d.AddDays(1).Add(T(18, 0)), Milestone.Leave, "Leave fires again the next day");

            var disabled = new Schedule(T(9, 0), T(18, 0), new LunchBreak(false, T(12, 0), T(13, 0)));
            var off = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(off, disabled, d.Add(T(12, 0)), Milestone.None, "A disabled lunch never starts");
            RequireMilestone(off, disabled, d.Add(T(12, 55)), Milestone.None, "A disabled lunch never ends");
            RequireMilestone(off, disabled, d.Add(new TimeSpan(17, 59, 59)), Milestone.None, "Disabled lunch before leaving time");
            RequireMilestone(off, disabled, d.Add(T(18, 0)), Milestone.Leave, "Leave still fires with a disabled lunch");
            var plain = new MilestoneReminder(d.Add(T(17, 55)));
            RequireMilestone(plain, Schedule.Default, d.Add(T(18, 0)), Milestone.Leave, "Leave fires without any lunch");

            var tenMinutes = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(12, 10)));
            var ten = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(ten, tenMinutes, d.Add(T(12, 0)), Milestone.LunchStarts, "A ten-minute lunch still starts");
            RequireMilestone(ten, tenMinutes, d.Add(T(12, 5)), Milestone.None, "A ten-minute lunch has no LunchEnding");
            RequireMilestone(ten, tenMinutes, d.Add(T(12, 10)), Milestone.None, "A ten-minute lunch has no end notice");

            var elevenMinutes = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(12, 11)));
            var eleven = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(eleven, elevenMinutes, d.Add(T(12, 0)), Milestone.LunchStarts, "An eleven-minute lunch starts");
            RequireMilestone(eleven, elevenMinutes, d.Add(new TimeSpan(12, 5, 59)), Milestone.None, "Before the eleven-minute LunchEnding");
            RequireMilestone(eleven, elevenMinutes, d.Add(T(12, 6)), Milestone.LunchEnding, "An eleven-minute lunch ends at 12:06");

            var night = new Schedule(T(22, 0), T(6, 0), new LunchBreak(true, T(23, 30), T(0, 2)));
            var overnight = new MilestoneReminder(d.Add(T(23, 29)));
            RequireMilestone(overnight, night, d.Add(T(23, 30)), Milestone.LunchStarts, "Overnight lunch start");
            RequireMilestone(overnight, night, d.Add(new TimeSpan(23, 56, 59)), Milestone.None, "Before the wrapped LunchEnding");
            RequireMilestone(overnight, night, d.Add(T(23, 57)), Milestone.LunchEnding, "LunchEnding wraps to 23:57");
            RequireMilestone(overnight, night, d.AddDays(1).Add(new TimeSpan(5, 59, 59)), Milestone.None, "Before the overnight leaving time");
            RequireMilestone(overnight, night, d.AddDays(1).Add(T(6, 0)), Milestone.Leave, "Overnight leaving time");

            var grace = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(grace, day, d.Add(T(13, 0)), Milestone.LunchStarts, "LunchStarts is valid for the whole lunch");
            Require(grace.RelevantUntil == d.Add(T(13, 0)), "LunchStarts stays relevant until the lunch end");
            var tooLate = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(tooLate, day, d.Add(T(13, 0)).AddTicks(1), Milestone.None, "A check past the grace period is silent");

            var endingInTime = new MilestoneReminder(d.Add(T(12, 30)));
            RequireMilestone(endingInTime, day, d.Add(T(13, 0)), Milestone.LunchEnding, "LunchEnding is valid for five minutes");
            Require(endingInTime.RelevantUntil == d.Add(T(13, 0)), "LunchEnding stays relevant until the lunch end");
            var endingTooLate = new MilestoneReminder(d.Add(T(12, 30)));
            RequireMilestone(endingTooLate, day, d.Add(T(13, 0)).AddTicks(1), Milestone.None, "LunchEnding past five minutes is silent");

            var leaveInTime = new MilestoneReminder(d.Add(T(17, 55)));
            RequireMilestone(leaveInTime, day, d.Add(T(18, 30)), Milestone.Leave, "Leave is valid for 30 minutes");
            Require(leaveInTime.RelevantUntil == d.Add(T(18, 30)), "Leave stays relevant for 30 minutes");
            var leaveTooLate = new MilestoneReminder(d.Add(T(17, 55)));
            RequireMilestone(leaveTooLate, day, d.Add(T(18, 30)).AddTicks(1), Milestone.None, "Leave past 30 minutes is silent");

            var slept = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(slept, day, d.Add(T(14, 0)), Milestone.None, "A check that slept past the lunch times is silent");
            RequireMilestone(slept, day, d.Add(new TimeSpan(17, 59, 59)), Milestone.None, "After sleep, before leaving time");
            RequireMilestone(slept, day, d.Add(T(18, 0)), Milestone.Leave, "Leave still fires after a sleep");

            var resumed = new MilestoneReminder(d.Add(T(11, 59)));
            RequireMilestone(resumed, day, d.Add(T(12, 6)), Milestone.LunchStarts,
                "A late check still reports the LunchStarts of six minutes ago");

            var reset = new MilestoneReminder(d.Add(T(11, 55)));
            reset.Reset(d.Add(new TimeSpan(12, 0, 10)));
            RequireMilestone(reset, day, d.Add(new TimeSpan(12, 0, 20)), Milestone.None, "Reset after the time passed is silent");
            RequireMilestone(reset, day, d.Add(T(12, 55)), Milestone.LunchEnding, "Reset keeps later milestones");

            var late = new MilestoneReminder(d.Add(new TimeSpan(12, 0, 10)));
            RequireMilestone(late, day, d.Add(new TimeSpan(12, 0, 20)), Milestone.None, "Constructed after the lunch start");
            RequireMilestone(late, day, d.Add(T(12, 55)), Milestone.LunchEnding, "Constructed after the lunch start still gets LunchEnding");
            RequireMilestone(late, day, d.AddDays(1).Add(T(12, 0)), Milestone.LunchStarts, "Next day after a late construction");

            var clockBack = new MilestoneReminder(d.Add(T(11, 55)));
            RequireMilestone(clockBack, day, d.Add(T(12, 0)), Milestone.LunchStarts, "Before a clock rollback");
            RequireMilestone(clockBack, day, d.Add(T(11, 58)), Milestone.None, "Clock rollback is silent");
            RequireMilestone(clockBack, day, d.Add(new TimeSpan(12, 0, 2)), Milestone.None, "Crossing the same time again is silent");
        }

        private static bool HasSweat(Bitmap bitmap)
        {
            for (int x = 23; x <= 28; x++)
                for (int y = 7; y <= 13; y++)
                {
                    Color pixel = bitmap.GetPixel(x, y);
                    if (Math.Abs(pixel.R - 91) <= 12 && Math.Abs(pixel.G - 184) <= 12 && Math.Abs(pixel.B - 245) <= 12)
                        return true;
                }
            return false;
        }

        private static bool SameRegion(Bitmap a, Bitmap b, int left, int right, int top, int bottom)
        {
            for (int x = left; x <= right; x++)
                for (int y = top; y <= bottom; y++)
                    if (a.GetPixel(x, y).ToArgb() != b.GetPixel(x, y).ToArgb()) return false;
            return true;
        }

        private static void VerifyLunchStrip()
        {
            ClockPalette palette = ClockPalette.For(ClockTheme.Dark);
            ClockPalette light = ClockPalette.For(ClockTheme.Light);
            using (var strip = new ClockStrip(1))
            using (var leave = new Bitmap(strip.Width, strip.Height))
            using (var lunch = new Bitmap(strip.Width, strip.Height))
            using (var lunchEnd = new Bitmap(strip.Width, strip.Height))
            using (var bitmap = new Bitmap(strip.Width, strip.Height))
            {
                strip.SetAppearance(0, true, ClockTheme.Dark);
                foreach (DisplayMode mode in new[] { DisplayMode.Clock, DisplayMode.Hours, DisplayMode.Seconds })
                {
                    strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.Leave), mode);
                    strip.DrawToBitmap(leave, strip.ClientRectangle);
                    strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.Lunch), mode);
                    strip.DrawToBitmap(lunch, strip.ClientRectangle);
                    strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.LunchEnd), mode);
                    strip.DrawToBitmap(lunchEnd, strip.ClientRectangle);
                    Require(!SameRegion(leave, lunch, 31, 88, 6, 22), mode + " label for Lunch must differ from Leave");
                    Require(!SameRegion(leave, lunchEnd, 31, 88, 6, 22), mode + " label for LunchEnd must differ from Leave");
                    Require(!SameRegion(lunch, lunchEnd, 31, 88, 6, 22), mode + " label for LunchEnd must differ from Lunch");
                }

                strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.Leave), DisplayMode.Clock);
                strip.DrawToBitmap(leave, strip.ClientRectangle);
                strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.Lunch), DisplayMode.Clock);
                strip.DrawToBitmap(lunch, strip.ClientRectangle);
                strip.Display(new Countdown(TimeSpan.FromHours(1), 0.5, CountdownTarget.LunchEnd), DisplayMode.Clock);
                strip.DrawToBitmap(lunchEnd, strip.ClientRectangle);
                Require(SameRegion(leave, lunchEnd, 89, 90, 6, 22), "A long lunch label must not reach into the clock digits (LunchEnd)");
                Require(SameRegion(leave, lunch, 89, 90, 6, 22), "A lunch label must not reach into the clock digits (Lunch)");

                foreach (DisplayMode mode in Enum.GetValues(typeof(DisplayMode)))
                {
                    strip.Display(new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.Lunch), mode);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    Require(bitmap.GetPixel(20, 28).ToArgb() == palette.Soon.ToArgb(),
                        mode + " Lunch target with 5 minutes left must use the Soon color");
                    strip.Display(new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.LunchEnd), mode);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    Require(bitmap.GetPixel(20, 28).ToArgb() == palette.Urgent.ToArgb(),
                        mode + " LunchEnd target with 5 minutes left must stay Urgent");
                }
                strip.Display(new Countdown(TimeSpan.FromMinutes(40), 0.5, CountdownTarget.Lunch), DisplayMode.Clock);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                Require(bitmap.GetPixel(20, 28).ToArgb() == palette.Normal.ToArgb(), "Lunch target with 40 minutes left is Normal");

                strip.SetAppearance(0, true, ClockTheme.Light);
                strip.Display(new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.Lunch), DisplayMode.Clock);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                Require(bitmap.GetPixel(20, 28).ToArgb() == light.Soon.ToArgb(), "Light theme Lunch target uses Soon");

                foreach (ClockTheme theme in MascotThemes)
                {
                    strip.SetAppearance(0, true, theme);
                    strip.Display(new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.Lunch), DisplayMode.Clock);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    Require(!HasSweat(bitmap), theme + " mascot must not sweat before lunch");
                    strip.Display(new Countdown(TimeSpan.FromMinutes(5), 0.5, CountdownTarget.LunchEnd), DisplayMode.Clock);
                    strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                    Require(HasSweat(bitmap), theme + " mascot must still sweat in the last minutes of lunch");
                }
            }
        }

        private static void VerifyWorkWeek()
        {
            Require(WorkWeek.Default == 0x1F && WorkWeek.Format(WorkWeek.Default) == "1111100" &&
                WorkWeek.Format(0x7F) == "1111111" && WorkWeek.Format(0) == "0000000", "Work week format, Monday first");
            Require(WorkWeek.Bit(DayOfWeek.Monday) == 1 && WorkWeek.Bit(DayOfWeek.Saturday) == 32 &&
                WorkWeek.Bit(DayOfWeek.Sunday) == 64 && WorkWeek.Format(WorkWeek.Bit(DayOfWeek.Sunday)) == "0000001",
                "Work week bits");
            int mask;
            for (int value = 0; value < 128; value++)
                Require(WorkWeek.TryParse(WorkWeek.Format(value), out mask) && mask == value, "Work week round trip " + value);
            foreach (string bad in new[] { null, "", "111110", "11111000", "11111x0", " 111110" })
                Require(!WorkWeek.TryParse(bad, out mask) && mask == WorkWeek.Default,
                    "Invalid work week text: " + (bad ?? "null"));
            Schedule schedule = Schedule.Default;
            Require(new ClockSettings(schedule, DisplayMode.Clock, workDays: 0).WorkDays == WorkWeek.Default &&
                new ClockSettings(schedule, DisplayMode.Clock, workDays: 0x80).WorkDays == WorkWeek.Default,
                "A mask without any day falls back to the default week");
        }

        private static DateTime D(int year, int month, int day)
        {
            return new DateTime(year, month, day);
        }

        private static void VerifyHolidays(string folder)
        {
            HolidayCalendar builtin = HolidayCalendar.Builtin;
            Require(HolidayCalendar.LastBuiltinYear == 2028, "Built-in holiday range");
            Require(builtin.NameOn(D(2026, 12, 25)) == "성탄절" && builtin.NameOn(D(2026, 3, 2)) == "대체공휴일" &&
                builtin.NameOn(D(2026, 5, 1)) == "노동절" && builtin.NameOn(D(2026, 7, 17)) == "제헌절" &&
                builtin.NameOn(D(2027, 2, 9)) == "대체공휴일" && builtin.NameOn(D(2028, 4, 12)) == "국회의원선거일" &&
                builtin.NameOn(D(2028, 10, 5)) == "대체공휴일", "Built-in holidays and substitute days");
            Require(builtin.IsHoliday(D(2026, 12, 25).AddHours(23)) && !builtin.IsHoliday(D(2026, 12, 24)) &&
                builtin.NameOn(D(2026, 12, 24)) == null, "Holidays are whole dates");

            var user = new HolidayCalendar(new[]
            {
                "# 2027-03-18 주석", "", "garbage", "2027-13-01 잘못된 날짜", "2027-03-15 창립기념일",
                "  2027-03-16  ", "  2027-03-17   전사 휴무  ", "-2027-05-05", "- 2026-12-25 출근"
            });
            Require(user.NameOn(D(2027, 3, 15)) == "창립기념일" && user.NameOn(D(2027, 3, 16)) == "휴일" &&
                user.NameOn(D(2027, 3, 17)) == "전사 휴무" && !user.IsHoliday(D(2027, 3, 18)),
                "User lines add holidays; comments and invalid lines are ignored");
            Require(!user.IsHoliday(D(2027, 5, 5)) && !user.IsHoliday(D(2026, 12, 25)) && user.IsHoliday(D(2027, 3, 1)),
                "A leading minus removes only that built-in holiday");
            Require(builtin.IsHoliday(D(2027, 5, 5)) && builtin.IsHoliday(D(2026, 12, 25)),
                "User lines must not change the built-in calendar");

            string root = Path.Combine(folder, "holidays-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, "holidays.txt");
            try
            {
                HolidayCalendar loaded;
                Require(HolidayCalendar.TryLoad(path, out loaded) && loaded == builtin && HolidayCalendar.Load(path) == builtin,
                    "A missing holiday file means the built-in calendar");
                HolidayCalendar.EnsureUserFile(path);
                Require(File.Exists(path) && File.ReadAllLines(path).All(line => line.StartsWith("#", StringComparison.Ordinal)),
                    "The holiday template contains only comments");
                Require(!HolidayCalendar.Load(path).IsHoliday(D(2027, 3, 15)) &&
                    HolidayCalendar.Load(path).IsHoliday(D(2027, 3, 1)), "The template changes no holiday");
                File.WriteAllLines(path, new[] { "2027-03-15 창립기념일" });
                HolidayCalendar.EnsureUserFile(path);
                Require(HolidayCalendar.Load(path).NameOn(D(2027, 3, 15)) == "창립기념일",
                    "Ensuring the file must keep the user's lines, and Load must read them");
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Require(!HolidayCalendar.TryLoad(path, out loaded) && loaded == null,
                        "A locked holiday file reports failure so it is retried");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void VerifyWorkCalendar()
        {
            HolidayCalendar builtin = HolidayCalendar.Builtin;
            var week = new WorkCalendar(WorkWeek.Default, true, builtin);
            Require(week.IsWorkDay(D(2026, 12, 24)) && week.DayOffName(D(2026, 12, 24)) == null &&
                week.DayOffName(D(2026, 12, 25)) == "성탄절" && week.DayOffName(D(2026, 12, 26)) == "주말" &&
                week.DayOffName(D(2026, 12, 27)) == "주말", "Weekday, holiday and weekend names");
            Require(week.DayOffName(D(2026, 8, 15)) == "광복절", "A holiday name wins over the weekend");
            Require(new WorkCalendar(WorkWeek.Default, false, builtin).IsWorkDay(D(2026, 12, 25)),
                "Holidays count as work days when not skipped");
            var noMonday = new WorkCalendar(WorkWeek.Default & ~WorkWeek.Bit(DayOfWeek.Monday), true, builtin);
            Require(noMonday.DayOffName(D(2026, 11, 23)) == "휴무일", "A weekday left out of the week");
            var withSaturday = new WorkCalendar(WorkWeek.Default | WorkWeek.Bit(DayOfWeek.Saturday), true, builtin);
            Require(withSaturday.IsWorkDay(D(2026, 12, 26)) && !withSaturday.IsWorkDay(D(2026, 12, 27)), "Saturday worker");
            Require(week.WorkDaysInMonth(2026, 11) == 21 && week.WorkDaysInMonth(2026, 12) == 22 &&
                new WorkCalendar(WorkWeek.Default, false, builtin).WorkDaysInMonth(2026, 12) == 23,
                "Work days in a month follow the week and holidays");
            var user = new HolidayCalendar(new[] { "2026-12-24 창립기념일" });
            Require(new WorkCalendar(WorkWeek.Default, true, user).DayOffName(D(2026, 12, 24)) == "창립기념일",
                "A user holiday is a day off");
            // 52,800,000 / 12 / 22 work days
            Require(PayEstimate.At(52800000, D(2026, 12, 24), 1, week) == 200000 &&
                PayEstimate.At(52800000, D(2026, 12, 25), 1, week) == 0 &&
                PayEstimate.At(52800000, D(2026, 12, 25), 1, week, true) == 200000,
                "Daily pay divides by work days; a duty day is paid");
        }

        private static void VerifyDayOffCountdown()
        {
            HolidayCalendar builtin = HolidayCalendar.Builtin;
            var settings = new ClockSettings(Schedule.Default, DisplayMode.Clock, annualSalary: 52800000);
            foreach (var entry in new[]
            {
                Tuple.Create(D(2026, 12, 25), "성탄절"), Tuple.Create(D(2026, 12, 26), "주말")
            })
            {
                DateTime now = entry.Item1.AddHours(10);
                Countdown off = settings.CountdownAt(now, builtin);
                Require(off.Target == CountdownTarget.DayOff && off.DayOffName == entry.Item2 &&
                    off.Remaining == TimeSpan.Zero && off.Progress == 0 && off.Finished &&
                    off.Stage == CountdownStage.Finished && settings.EarnedAt(now, off, builtin) == 0,
                    "Day-off countdown: " + entry.Item2);
            }
            DateTime work = D(2026, 12, 24).AddHours(18);
            Countdown leave = settings.CountdownAt(work, builtin);
            Require(leave.Target == CountdownTarget.Leave && leave.DayOffName == null &&
                settings.EarnedAt(work, leave, builtin) == 200000, "A work day counts and pays");
            var ignoresHolidays = new ClockSettings(Schedule.Default, DisplayMode.Clock, skipHolidays: false);
            Require(ignoresHolidays.CountdownAt(D(2026, 12, 25).AddHours(10), builtin).Target == CountdownTarget.Leave,
                "Holidays off: a holiday counts down");
            var night = new ClockSettings(new Schedule(T(22, 0), T(6, 0)), DisplayMode.Clock);
            Require(night.CountdownAt(D(2026, 12, 26).AddHours(2), builtin).Target == CountdownTarget.DayOff &&
                night.CountdownAt(D(2026, 12, 25).AddHours(2), builtin).Target == CountdownTarget.Leave,
                "An overnight shift takes the day-off state of its starting date");

            using (var strip = new ClockStrip(1))
            using (var bitmap = new Bitmap(strip.Width, strip.Height))
            {
                strip.SetAppearance(0, true, ClockTheme.Dark);
                strip.Display(Countdown.DayOff("주말"), DisplayMode.Clock);
                strip.DrawToBitmap(bitmap, strip.ClientRectangle);
                int background = ClockPalette.For(ClockTheme.Dark).Background.ToArgb();
                Require(bitmap.GetPixel(20, 28).ToArgb() == background && bitmap.GetPixel(210, 28).ToArgb() == background,
                    "A day off draws no progress bar");
            }
        }

        private static void VerifyOvertime()
        {
            DateTime date = D(2026, 11, 23);
            Require(Schedule.Default.At(date.AddHours(17)).Overtime == TimeSpan.Zero &&
                Schedule.Default.At(date.AddHours(18)).Overtime == TimeSpan.Zero, "No overtime until after leaving time");
            var lunch = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(13, 0)));
            foreach (Schedule schedule in new[] { Schedule.Default, lunch })
            {
                Countdown late = schedule.At(date.AddHours(19.5));
                Require(late.Finished && late.Remaining == TimeSpan.Zero && late.Overtime == TimeSpan.FromMinutes(90),
                    "Overtime counts from leaving time");
                Countdown shown = late.AsOvertime();
                Require(shown.Seconds == "01:30:00", "Overtime composite time");
                CheckTotal(shown, DisplayMode.Hours, "1.5", "시");
                CheckTotal(shown, DisplayMode.Minutes, "90", "분");
                CheckTotal(shown, DisplayMode.Seconds, "5,400", "초");
            }
        }

        private static void CheckHours(Schedule schedule, TimeSpan start, TimeSpan end, bool lunch, string scenario)
        {
            Require(schedule.Start == start && schedule.End == end && schedule.Lunch.Enabled == lunch,
                scenario + " (got " + schedule.Start + "-" + schedule.End + ", lunch " + schedule.Lunch.Enabled + ")");
        }

        private static void VerifyHalfDays()
        {
            var noon = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(12, 0), T(13, 0)));
            CheckHours(noon.HalfDayMorningOff(), T(14, 0), T(18, 0), false, "Morning off with lunch");
            CheckHours(noon.HalfDayAfternoonOff(), T(9, 0), T(14, 0), true, "Afternoon off with lunch");
            CheckHours(Schedule.Default.HalfDayMorningOff(), T(13, 30), T(18, 0), false, "Morning off without lunch");
            CheckHours(Schedule.Default.HalfDayAfternoonOff(), T(9, 0), T(13, 30), false, "Afternoon off without lunch");
            var late = new Schedule(T(9, 0), T(18, 0), new LunchBreak(true, T(14, 0), T(15, 0)));
            CheckHours(late.HalfDayMorningOff(), T(13, 0), T(18, 0), true, "Morning off keeps a late lunch");
            CheckHours(late.HalfDayAfternoonOff(), T(9, 0), T(13, 0), false, "Afternoon off drops a late lunch");
            var odd = new Schedule(T(9, 0), T(18, 1), new LunchBreak(true, T(12, 0), T(13, 0)));
            CheckHours(odd.HalfDayMorningOff(), T(14, 1), T(18, 1), false, "Half of the work is rounded down");
        }

        private static void VerifyTodayOverride()
        {
            HolidayCalendar builtin = HolidayCalendar.Builtin;
            DateTime monday = D(2026, 11, 23), saturday = D(2026, 11, 21), tuesday = D(2026, 11, 24);
            DayOverride rest = DayOverride.Rest(monday.AddHours(15));
            Require(rest.Date == monday && rest.Off && rest.Format() == "2026-11-23 Off", "Rest format");
            DayOverride hours = DayOverride.Hours(monday, T(10, 0), T(16, 0));
            Require(!hours.Off && hours.Format() == "2026-11-23 10:00-16:00", "Hours format");
            DayOverride parsed = DayOverride.Parse(hours.Format());
            Require(parsed != null && parsed.Date == monday && !parsed.Off && parsed.Start == T(10, 0) && parsed.End == T(16, 0),
                "Hours round trip");
            parsed = DayOverride.Parse(rest.Format());
            Require(parsed != null && parsed.Date == monday && parsed.Off, "Rest round trip");
            foreach (string bad in new[]
            {
                null, "", "2026-11-23", "2026/11/23 Off", "2026-13-01 Off", "2026-11-23 Off x", "2026-11-23 rest",
                "2026-11-23 10:00", "2026-11-23 10:00-10:00", "2026-11-23 25:00-26:00"
            })
                Require(DayOverride.Parse(bad) == null, "Invalid override text: " + (bad ?? "null"));

            var lunch = new LunchBreak(true, T(12, 0), T(13, 0));
            var plain = new ClockSettings(new Schedule(T(9, 0), T(18, 0), lunch), DisplayMode.Clock, annualSalary: 50400000);
            ClockSettings off = plain.WithOverride(rest);
            DateTime at = monday.AddHours(11);
            Countdown today = off.CountdownAt(at, builtin);
            Require(off.ActiveOverride(at) == rest && today.Target == CountdownTarget.DayOff && today.DayOffName == "오늘 쉼" &&
                off.EarnedAt(at, today, builtin) == 0 && off.IsDayOff(monday, builtin), "Rest today");
            Require(off.ActiveOverride(tuesday.AddHours(11)) == null && !off.IsDayOff(tuesday, builtin) &&
                off.CountdownAt(tuesday.AddHours(11), builtin).Target == CountdownTarget.Lunch,
                "The next day returns to the saved schedule after a rest day");
            Require(off.ActiveOverride(monday.AddDays(-1).AddHours(11)) == null, "A future override is not active yet");

            ClockSettings custom = plain.WithOverride(hours);
            CheckHours(custom.ScheduleAt(at), T(10, 0), T(16, 0), true, "Custom hours keep a lunch that fits");
            CheckHours(custom.ScheduleFor(monday), T(10, 0), T(16, 0), true, "The work date uses the custom hours");
            CheckHours(custom.ScheduleFor(tuesday), T(9, 0), T(18, 0), true, "Another date uses the saved hours");
            CheckHours(custom.ScheduleAt(tuesday.AddHours(11)), T(9, 0), T(18, 0), true, "The next day restores the saved hours");
            Require(custom.CountdownAt(monday.AddHours(15), builtin).Remaining == TimeSpan.FromHours(1),
                "Custom hours drive the countdown");
            CheckHours(custom.Schedule, T(9, 0), T(18, 0), true, "The saved schedule is untouched");
            Require(custom.WithDisplay(DisplayMode.Minutes).TodayOverride == hours &&
                custom.WithTheme(ClockTheme.Light).TodayOverride == hours && custom.WithOverride(null).TodayOverride == null,
                "Display and theme changes keep the override; 원래대로 clears it");

            foreach (DateTime dayOff in new[] { saturday, D(2026, 12, 25) })
            {
                ClockSettings duty = plain.WithOverride(DayOverride.Hours(dayOff, T(9, 0), T(18, 0)));
                DateTime end = dayOff.AddHours(18);
                Countdown work = duty.CountdownAt(end, builtin);
                Require(work.Target == CountdownTarget.Leave && !duty.IsDayOff(dayOff, builtin) &&
                    duty.EarnedAt(end, work, builtin) > 0, "Hours entered on a day off make it a work day " + dayOff);
            }
            // 50,400,000 / 12 / 21 November work days
            ClockSettings saturdayDuty = plain.WithOverride(DayOverride.Hours(saturday, T(9, 0), T(18, 0)));
            Require(saturdayDuty.EarnedAt(saturday.AddHours(18),
                saturdayDuty.CountdownAt(saturday.AddHours(18), builtin), builtin) == 200000, "Pay on a duty day");

            var reversed = plain.WithOverride(DayOverride.Hours(monday, T(16, 0), T(10, 0)));
            Require(reversed.ActiveOverride(at) == null && !reversed.IsDayOff(monday, builtin),
                "Hand-edited hours that are not a same-day window are ignored");
            CheckHours(reversed.ScheduleFor(monday), T(9, 0), T(18, 0), true, "Ignored hours keep the saved schedule");

            var night = new ClockSettings(new Schedule(T(22, 0), T(6, 0)), DisplayMode.Clock);
            foreach (DayOverride change in new[] { rest, hours })
            {
                ClockSettings ignored = night.WithOverride(change);
                Require(!ignored.SupportsOverride && ignored.ActiveOverride(monday.AddHours(23)) == null &&
                    !ignored.IsDayOff(monday, builtin) &&
                    ignored.CountdownAt(monday.AddHours(23), builtin).Target == CountdownTarget.Leave,
                    "An overnight shift ignores today-only changes");
                CheckHours(ignored.ScheduleFor(monday), T(22, 0), T(6, 0), false, "Overnight schedule is unchanged");
            }
        }

        private static void CheckPayday(int payday, int year, int month, DateTime expected, HolidayCalendar holidays = null)
        {
            DateTime actual = PaydayRule.In(payday, year, month, holidays);
            Require(actual == expected, "Payday " + payday + " of " + year + "-" + month + " (got " + actual.ToString("yyyy-MM-dd") + ")");
        }

        private static void VerifyPayday()
        {
            CheckPayday(31, 2028, 2, D(2028, 2, 29));
            CheckPayday(31, 2027, 4, D(2027, 4, 30));
            // Feb 28 2027 is a Sunday
            CheckPayday(31, 2027, 2, D(2027, 2, 26));
            CheckPayday(25, 2026, 12, D(2026, 12, 24));
            // Aug 16 2027 is a substitute holiday after a weekend
            CheckPayday(16, 2027, 8, D(2027, 8, 13));
            CheckPayday(1, 2027, 1, D(2026, 12, 31));
            CheckPayday(1, 2027, 5, D(2027, 4, 30));
            CheckPayday(25, 2026, 12, D(2026, 12, 23), new HolidayCalendar(new[] { "2026-12-24 창립기념일" }));

            Require(PaydayRule.Next(1, D(2026, 12, 23), null) == D(2026, 12, 31) &&
                PaydayRule.Next(1, D(2026, 12, 31).AddHours(23), null) == D(2026, 12, 31) &&
                PaydayRule.Next(1, D(2027, 1, 1), null) == D(2027, 2, 1),
                "A 1st payday moved into the previous month");
            Require(PaydayRule.Next(25, D(2026, 12, 25), null) == D(2027, 1, 25), "Next month after a moved payday passed");

            HolidayCalendar builtin = HolidayCalendar.Builtin;
            var settings = new ClockSettings(Schedule.Default, DisplayMode.Payday, payday: 25);
            Require(settings.Display == DisplayMode.Payday &&
                settings.PaydayDaysLeft(D(2026, 12, 22).AddHours(23), builtin) == 2 &&
                settings.PaydayDaysLeft(D(2026, 12, 24), builtin) == 0, "Days until payday");
            var none = new ClockSettings(Schedule.Default, DisplayMode.Payday);
            Require(none.Display == DisplayMode.Clock && none.PaydayDaysLeft(D(2026, 12, 24), builtin) == null,
                "Without a payday the D-day display falls back to the clock");
            Require(new ClockSettings(Schedule.Default, DisplayMode.Clock, payday: 40).Payday == 31 &&
                new ClockSettings(Schedule.Default, DisplayMode.Clock, payday: -1).Payday == 0, "Payday is clamped");
        }

        private static void VerifyReminderParsing(string folder)
        {
            string longText = new string('a', ReminderList.MaxTextLength + 5);
            var list = new ReminderList(new[]
            {
                "  17:30 일일 보고 쓰기  ", "9:05\t아침", "퇴근-30 타임시트 입력", "출근+10 메일 확인", "퇴근+0 지금",
                "출근-720 " + longText,
                "# 10:00 주석", "", "17:30", "25:00 x", "10:60 x", "퇴근-721 x", "퇴근-1234 x", "퇴근- x", "퇴근30 x",
                "퇴근*5 x", "점심-5 x", "출근+1a x", "아무 말"
            });
            Require(list.Count == 6, "Only well-formed reminder lines are read (got " + list.Count + ")");
            var settings = new ClockSettings(Schedule.Default, DisplayMode.Clock);
            DateTime date = D(2026, 11, 23);
            List<ReminderOccurrence> today = list.Occurrences(settings, date.AddHours(12))
                .Where(o => o.WorkDate == date && o.Due >= date.AddDays(-1) && o.Due < date.AddDays(1)).ToList();
            Func<string, DateTime, string, bool> has = (text, due, describe) => today.Any(o =>
                o.Reminder.Text == text && o.Due == due && o.Reminder.Describe() == describe);
            Require(has("일일 보고 쓰기", date.Add(T(17, 30)), "17:30 알림"), "Clock reminder");
            Require(has("아침", date.Add(T(9, 5)), "09:05 알림"), "Single-digit hour and tab separator");
            Require(has("타임시트 입력", date.Add(T(17, 30)), "퇴근 30분 전"), "30 minutes before leaving");
            Require(has("메일 확인", date.Add(T(9, 10)), "출근 10분 후"), "10 minutes after arriving");
            Require(has("지금", date.Add(T(18, 0)), "퇴근 시각"), "At leaving time");
            Require(has(longText.Substring(0, ReminderList.MaxTextLength), date.Add(T(9, 0)).AddMinutes(-720), "출근 720분 전"),
                "Long text is cut and the largest offset is accepted");

            Require(new ReminderList(Enumerable.Range(0, ReminderList.MaxReminders + 10).Select(i => "10:00 " + i)).Count ==
                ReminderList.MaxReminders, "The reminder count is limited");

            string root = Path.Combine(folder, "reminders-" + Guid.NewGuid().ToString("N"));
            string path = Path.Combine(root, "reminders.txt");
            try
            {
                ReminderList loaded;
                Require(ReminderList.TryLoad(path, out loaded) && loaded == ReminderList.Empty &&
                    ReminderList.Load(path).Count == 0, "A missing reminder file is empty");
                ReminderList.EnsureUserFile(path);
                Require(File.Exists(path) && ReminderList.Load(path).Count == 0, "The template enables nothing");
                File.WriteAllLines(path, File.ReadAllLines(path).Select(line =>
                    line.StartsWith("#17", StringComparison.Ordinal) || line.StartsWith("#퇴근-30", StringComparison.Ordinal) ||
                    line.StartsWith("#출근+10", StringComparison.Ordinal) ? line.Substring(1) : line).ToArray());
                ReminderList.EnsureUserFile(path);
                Require(ReminderList.Load(path).Count == 3, "Uncommented template examples are valid and are kept");
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    Require(!ReminderList.TryLoad(path, out loaded) && loaded == null,
                        "A locked reminder file reports failure so it is retried");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        // The texts due at a moment, in due order.
        private static void CheckDue(ReminderList list, ClockSettings settings, DateTime now, params string[] expected)
        {
            string actual = string.Join(",", list.DueAt(settings, HolidayCalendar.Builtin, now)
                .Select(o => o.Reminder.Text).OrderBy(text => text, StringComparer.Ordinal).ToArray());
            Require(actual == string.Join(",", expected),
                "Reminders due at " + now.ToString("yyyy-MM-dd HH:mm:ss") + " (got " + actual + ")");
        }

        private static void VerifyReminderTimes()
        {
            HolidayCalendar builtin = HolidayCalendar.Builtin;
            var list = new ReminderList(new[] { "퇴근-30 leave", "출근+10 start", "15:00 clock" });
            var settings = new ClockSettings(Schedule.Default, DisplayMode.Clock);
            DateTime monday = D(2026, 11, 23), tuesday = D(2026, 11, 24), saturday = D(2026, 11, 21);

            CheckDue(list, settings, monday.Add(T(9, 10)).AddTicks(-1));
            CheckDue(list, settings, monday.Add(T(9, 10)), "start");
            CheckDue(list, settings, monday.Add(T(15, 0)), "clock");
            CheckDue(list, settings, monday.Add(T(17, 30)), "leave");
            CheckDue(list, settings, monday.Add(T(17, 40)), "leave");
            CheckDue(list, settings, monday.Add(T(17, 40)).AddTicks(1));
            foreach (DateTime dayOff in new[] { saturday, D(2026, 12, 25) })
                foreach (TimeSpan time in new[] { T(9, 10), T(15, 0), T(17, 30) })
                    CheckDue(list, settings, dayOff.Add(time));

            ClockSettings morningOff = settings.WithOverride(DayOverride.Hours(monday, T(13, 30), T(18, 0)));
            CheckDue(list, morningOff, monday.Add(T(9, 10)));
            CheckDue(list, morningOff, monday.Add(T(13, 40)), "start");
            CheckDue(list, morningOff, tuesday.Add(T(9, 10)), "start");
            ClockSettings afternoonOff = settings.WithOverride(DayOverride.Hours(monday, T(9, 0), T(13, 30)));
            CheckDue(list, afternoonOff, monday.Add(T(13, 0)), "leave");
            CheckDue(list, afternoonOff, monday.Add(T(17, 30)));
            ClockSettings rest = settings.WithOverride(DayOverride.Rest(monday));
            foreach (TimeSpan time in new[] { T(9, 10), T(15, 0), T(17, 30) })
                CheckDue(list, rest, monday.Add(time));
            CheckDue(list, rest, tuesday.Add(T(15, 0)), "clock");
            ClockSettings duty = settings.WithOverride(DayOverride.Hours(saturday, T(9, 0), T(18, 0)));
            CheckDue(list, duty, saturday.Add(T(17, 30)), "leave");

            ReminderOccurrence next = list.NextToday(settings, builtin, monday.Add(T(9, 0)));
            Require(next != null && next.Reminder.Text == "start" && next.Due == monday.Add(T(9, 10)), "Next reminder today");
            next = list.NextToday(settings, builtin, monday.Add(T(9, 10)));
            Require(next != null && next.Reminder.Text == "clock", "A reminder already due is not the next one");
            Require(list.NextToday(settings, builtin, monday.Add(T(17, 30))) == null &&
                list.NextToday(settings, builtin, saturday.Add(T(8, 0))) == null, "No more reminders today or on a day off");
            Require(list.DueAt(settings, builtin, monday.Add(T(15, 0))).Single().Key ==
                list.DueAt(settings, builtin, monday.Add(T(15, 1))).Single().Key, "An occurrence keeps its key");

            // Overnight: Friday 22:00 to Saturday 06:00 belongs to Friday.
            var night = new ClockSettings(new Schedule(T(22, 0), T(6, 0)), DisplayMode.Clock);
            var nightList = new ReminderList(new[] { "퇴근-30 leave", "출근-10 start", "01:00 clock" });
            DateTime friday = D(2026, 11, 20);
            CheckDue(nightList, night, friday.Add(T(21, 50)), "start");
            CheckDue(nightList, night, saturday.Add(T(1, 0)), "clock");
            CheckDue(nightList, night, saturday.Add(T(5, 30)), "leave");
            CheckDue(nightList, night, saturday.Add(T(21, 50)));
            CheckDue(nightList, night, D(2026, 11, 22).Add(T(1, 0)));
            CheckDue(nightList, night, monday.Add(T(1, 0)));
            CheckDue(nightList, night, monday.Add(T(21, 50)), "start");

            // The offset itself crosses midnight.
            var lateNight = new ClockSettings(new Schedule(T(23, 55), T(8, 0)), DisplayMode.Clock);
            var after = new ReminderList(new[] { "출근+10 after" });
            CheckDue(after, lateNight, saturday.Add(T(0, 5)), "after");
            CheckDue(after, lateNight, saturday.Add(T(0, 15)), "after");
            CheckDue(after, lateNight, D(2026, 11, 22).Add(T(0, 5)));
            var early = new ClockSettings(new Schedule(T(18, 0), T(0, 10)), DisplayMode.Clock);
            var before = new ReminderList(new[] { "퇴근-30 before" });
            CheckDue(before, early, friday.Add(T(23, 40)), "before");
            CheckDue(before, early, friday.Add(T(23, 50)), "before");
            CheckDue(before, early, saturday.Add(T(23, 40)));
        }

        private static void VerifyCalendarSettings(string folder)
        {
            string path = Path.Combine(folder, "calendar-" + Guid.NewGuid().ToString("N") + ".txt");
            var store = new SettingsFile(path);
            try
            {
                // Save keeps only the override in force now, so this one is dated today.
                DateTime today = DateTime.Today;
                var original = new ClockSettings(Schedule.Default, DisplayMode.Payday, showOvertime: true, workDays: 0x3F,
                    skipHolidays: false, payday: 31, todayOverride: DayOverride.Hours(today, T(10, 0), T(16, 0)));
                store.Save(original);
                string[] lines = File.ReadAllLines(path);
                Require(lines.Length == 18 && lines[2] == "Payday" && lines[13] == "True" && lines[14] == "1111110" &&
                    lines[15] == "False" && lines[16] == "31" && lines[17] == today.ToString("yyyy-MM-dd") + " 10:00-16:00",
                    "Newer settings are saved on lines 14 to 18");
                ClockSettings loaded = store.Load();
                Require(loaded.ShowOvertime && loaded.WorkDays == 0x3F && !loaded.SkipHolidays && loaded.Payday == 31 &&
                    loaded.Display == DisplayMode.Payday && loaded.TodayOverride != null &&
                    loaded.TodayOverride.Date == today && !loaded.TodayOverride.Off &&
                    loaded.TodayOverride.Start == T(10, 0) && loaded.TodayOverride.End == T(16, 0),
                    "Newer settings round trip");
                RequireSameExceptColor(loaded, original, "Calendar round trip");

                store.Save(original.WithOverride(DayOverride.Rest(today)));
                Require(store.Load().TodayOverride != null && store.Load().TodayOverride.Off, "A rest day round trips");
                store.Save(original.WithOverride(DayOverride.Rest(today.AddDays(-1))));
                Require(File.ReadAllLines(path)[17] == "" && store.Load().TodayOverride == null,
                    "A stale override is not written back");

                File.WriteAllLines(path, lines.Take(13));
                ClockSettings old = store.Load();
                Require(!old.ShowOvertime && old.WorkDays == WorkWeek.Default && old.SkipHolidays && old.Payday == 0 &&
                    old.TodayOverride == null && old.Display == DisplayMode.Clock, "A thirteen-line file loads the defaults");

                string[] broken = (string[])lines.Clone();
                broken[13] = "yes";
                broken[14] = "11111";
                broken[15] = "maybe";
                broken[16] = "abc";
                broken[17] = "junk";
                File.WriteAllLines(path, broken);
                ClockSettings damaged = store.Load();
                Require(!damaged.ShowOvertime && damaged.WorkDays == WorkWeek.Default && damaged.SkipHolidays &&
                    damaged.Payday == 0 && damaged.TodayOverride == null && damaged.Display == DisplayMode.Clock &&
                    damaged.Schedule.Start == T(9, 0), "Damaged newer values fall back without losing the schedule");
                foreach (string badPayday in new[] { "-1", "32" })
                {
                    broken[16] = badPayday;
                    File.WriteAllLines(path, broken);
                    Require(store.Load().Payday == 0, "Payday out of range " + badPayday);
                }
                broken[14] = "0000000";
                File.WriteAllLines(path, broken);
                Require(store.Load().WorkDays == WorkWeek.Default, "A week without work days falls back");
            }
            finally { File.Delete(path); }
        }

        private static void VerifyCalendarDialog()
        {
            string[] dayKeys = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            DayOverride change = DayOverride.Rest(DateTime.Today);
            var initial = new ClockSettings(Schedule.Default, DisplayMode.Clock, showOvertime: true, workDays: 0x21,
                skipHolidays: false, payday: 10, todayOverride: change);
            ClockSettings stored = null;
            using (var dialog = new ClockSettingsDialog(initial, null))
            {
                var days = dayKeys.Select(key => Find<CheckBox>(dialog, "WorkDay" + key)).ToArray();
                var skip = Find<CheckBox>(dialog, "SkipHolidays");
                var payday = Find<ComboBox>(dialog, "Payday");
                var overtime = Find<CheckBox>(dialog, "ShowOvertime");
                var display = Find<ComboBox>(dialog, "DisplayMode");
                var feedback = Find<Label>(dialog, "Feedback");
                Require(days.Select(box => box.Checked).SequenceEqual(new[] { true, false, false, false, false, true, false }) &&
                    !skip.Checked && payday.Items.Count == 32 && payday.SelectedIndex == 10 && overtime.Checked,
                    "The dialog shows the saved calendar settings");
                dialog.StoreSettings = delegate(ClockSettings settings) { stored = settings; };
                dialog.Shown += delegate
                {
                    days[0].Checked = days[5].Checked = false;
                    dialog.AcceptButton.PerformClick();
                    Require(stored == null && dialog.DialogResult == DialogResult.None && feedback.Text.Contains("근무 요일"),
                        "Saving without any work day is refused");
                    days[1].Checked = days[6].Checked = true;
                    display.SelectedIndex = (int)DisplayMode.Payday;
                    payday.SelectedIndex = 0;
                    dialog.AcceptButton.PerformClick();
                    Require(stored == null && dialog.DialogResult == DialogResult.None && feedback.Text.Contains("월급날"),
                        "The D-day display needs a payday");
                    payday.SelectedIndex = 25;
                    skip.Checked = true;
                    overtime.Checked = false;
                    dialog.AcceptButton.PerformClick();
                };
                Require(dialog.ShowDialog() == DialogResult.OK, "Save did not close settings");
            }
            Require(stored != null && stored.WorkDays == (WorkWeek.Bit(DayOfWeek.Tuesday) | WorkWeek.Bit(DayOfWeek.Sunday)) &&
                stored.SkipHolidays && stored.Payday == 25 && !stored.ShowOvertime && stored.Display == DisplayMode.Payday &&
                stored.TodayOverride == change, "The dialog stores the calendar settings and keeps today's change");
        }

        // Contracts agreed for the next release; every failing check is listed.
        private static void VerifyRegressions()
        {
            var failures = new List<string>();
            Action<double, DisplayMode, string> overtime = (seconds, mode, expected) =>
            {
                string unit;
                string actual = new Countdown(TimeSpan.Zero, 1, CountdownTarget.Leave, TimeSpan.FromSeconds(seconds))
                    .AsOvertime().FormatTotal(mode, out unit);
                if (actual != expected)
                    failures.Add("Overtime " + mode + " after " + seconds + "s: expected " + expected + ", got " + actual);
            };
            overtime(10, DisplayMode.Minutes, "0");
            overtime(90, DisplayMode.Minutes, "1");
            overtime(60, DisplayMode.Hours, "0.0");
            overtime(360, DisplayMode.Hours, "0.1");
            overtime(660, DisplayMode.Hours, "0.1");
            overtime(1.5, DisplayMode.Seconds, "1");
            overtime(1.5, DisplayMode.Binary, "0b1");

            var tabbed = new HolidayCalendar(new[] { "2027-03-15\t창립기념일", "-2027-05-05\t메모" });
            if (tabbed.NameOn(D(2027, 3, 15)) != "창립기념일")
                failures.Add("Tab-separated holiday: expected 창립기념일, got " + (tabbed.NameOn(D(2027, 3, 15)) ?? "null"));
            if (tabbed.IsHoliday(D(2027, 5, 5)))
                failures.Add("Tab-separated removal: expected 2027-05-05 removed, got " + tabbed.NameOn(D(2027, 5, 5)));
            Require(failures.Count == 0, "Regressions:" + Environment.NewLine + string.Join(Environment.NewLine, failures.ToArray()));
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr handle, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLayeredWindowAttributes(IntPtr window, out uint colorKey, out byte alpha, out uint flags);

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }
    }
}
