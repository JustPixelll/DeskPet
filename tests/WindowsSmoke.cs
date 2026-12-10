using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Accessibility;

namespace DeskPet.Tests
{
    // This runner lives outside the application. It only uses native window messages
    // and accessibility actions exposed by the packaged product.
    internal static class WindowsSmoke
    {
        private delegate bool WindowVisitor(IntPtr handle, IntPtr context);

        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, IntPtr context);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, WindowVisitor visitor, IntPtr context);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int limit);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr handle, int index);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr GetControlText(IntPtr handle, uint msg, UIntPtr limit, StringBuilder text,
            uint flags, uint timeout, out UIntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")]
        private static extern IntPtr SetControlText(IntPtr handle, uint msg, UIntPtr param, string text,
            uint flags, uint timeout, out UIntPtr result);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr handle, StringBuilder name, int limit);
        [DllImport("oleacc.dll")] private static extern int AccessibleObjectFromWindow(IntPtr handle, uint objectId,
            ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IAccessible accessible);

        private static Process app;

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length != 2) return 2;
            try
            {
                var start = new ProcessStartInfo(Path.GetFullPath(args[0])) { UseShellExecute = false };
                start.EnvironmentVariables["DESKPET_DATA_DIR"] = Path.GetFullPath(args[1]);
                app = Process.Start(start);
                if (app == null) throw new Exception("Could not launch the application.");
                string journalFile = Path.Combine(args[1], "journal.dat");
                WaitUntil("first-run setup", delegate { return File.Exists(journalFile); });
                ExerciseWindows();
                if (!File.Exists(journalFile))
                    throw new Exception("The test journal was not saved in its isolated directory.");
                Console.WriteLine("Passed on Windows: overlay, journal, rest and wake, conversation, focus, Starcatch, shutdown and local save.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                if (app != null && !app.HasExited)
                    Console.Error.WriteLine("Visible app windows: " + string.Join(" | ", VisibleTitles().ToArray()));
                return 1;
            }
            finally
            {
                if (app != null)
                {
                    if (!app.HasExited) { app.Kill(); app.WaitForExit(5000); }
                    app.Dispose();
                }
            }
        }

        private static void ExerciseWindows()
        {
            IntPtr pet = WaitHandle("the transparent desktop pet", delegate
            {
                return FindTop(delegate(string title, IntPtr h) {
                    const int layered = 0x80000, noActivate = 0x08000000, topmost = 8;
                    int flags = GetWindowLong(h, -20);
                    return title == "DeskPet" && (flags & (layered | noActivate | topmost)) == (layered | noActivate | topmost);
                });
            });
            // The sequence emitted by Windows for a recognized double click.
            Post(pet, 0x0201, 1); Post(pet, 0x0202, 0);
            Post(pet, 0x0203, 1); Post(pet, 0x0202, 0);
            IntPtr journal = WaitHandle("Yuzu's journal", delegate {
                return FindTop(delegate(string title, IntPtr unused) { return title.EndsWith("journal", StringComparison.OrdinalIgnoreCase); });
            });
            Invoke(journal, "Take a nap");
            Invoke(journal, "Wake Yuzu");
            Button(journal, "Take a nap");

            Invoke(journal, "Talk");
            IntPtr entry = InputControl(journal, ".EDIT.");
            UIntPtr response;
            if (SetControlText(entry, 0x000C, UIntPtr.Zero, "remember the paper comet", 2, 2000, out response) == IntPtr.Zero)
                throw new Exception("Could not type into the conversation.");
            Invoke(journal, "Send");
            Invoke(journal, "My note");
            IntPtr transcript = InputControl(journal, "RichEdit");
            WaitUntil("Yuzu to recall the note", delegate
            {
                string conversation = ReadText(transcript, 8000);
                return conversation.IndexOf("the paper comet", StringComparison.Ordinal) !=
                    conversation.LastIndexOf("the paper comet", StringComparison.Ordinal);
            });

            Invoke(journal, "Focus");
            Invoke(journal, "Start focus session");
            Invoke(journal, "Stop focus session");
            Button(journal, "Start focus session");

            Invoke(journal, "Together");
            Invoke(journal, "Play Starcatch");
            IntPtr game = WaitHandle("Starcatch", delegate {
                return FindTop(delegate(string title, IntPtr unused) { return title.StartsWith("Starcatch", StringComparison.Ordinal); });
            });
            Key(game, 0x0d); // Enter
            WaitTitle(game, "Playing");
            Key(game, 0x44); // D movement
            Key(game, 0x50); // P pause
            WaitTitle(game, "Paused");
            Key(game, 0x0d);
            WaitTitle(game, "Playing");
            Key(game, 0x1b); // Escape pauses, then exits the paused game
            WaitTitle(game, "Paused");
            Key(game, 0x1b);
            WaitUntil("Starcatch to close", delegate { return !IsWindowVisible(game); });
            Post(journal, 0x0010, 0);
            WaitUntil("journal to close", delegate { return !IsWindowVisible(journal); });
            Post(pet, 0x0010, 0);
            if (!app.WaitForExit(10000) || app.ExitCode != 0)
                throw new Exception("DeskPet did not shut down cleanly.");
        }

        private static void WaitTitle(IntPtr h, string state)
        {
            WaitUntil("Starcatch to enter " + state, delegate {
                return Title(h).IndexOf(state, StringComparison.OrdinalIgnoreCase) >= 0;
            });
        }

        private static void Key(IntPtr h, int key)
        {
            Post(h, 0x0100, key);
            Post(h, 0x0101, key);
        }

        private static void Post(IntPtr h, uint msg, int wParam)
        {
            if (!PostMessage(h, msg, new IntPtr(wParam), IntPtr.Zero))
                throw new Exception("The test could not post input to the application.");
        }

        private static void WaitUntil(string description, Func<bool> test)
        {
            var elapsed = Stopwatch.StartNew();
            while (elapsed.ElapsedMilliseconds < 12000)
            {
                if (test()) return;
                if (app.HasExited) throw new Exception("DeskPet exited while waiting for " + description + ".");
                Thread.Sleep(80);
            }
            throw new TimeoutException("Timed out waiting for " + description + ".");
        }

        private static IntPtr WaitHandle(string description, Func<IntPtr> find)
        {
            IntPtr result = IntPtr.Zero;
            WaitUntil(description, delegate { result = find(); return result != IntPtr.Zero; });
            return result;
        }

        private static IntPtr FindTop(Func<string, IntPtr, bool> predicate)
        {
            IntPtr result = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr unused)
            {
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid != app.Id || !IsWindowVisible(h) || !predicate(Title(h), h)) return true;
                result = h;
                return false;
            }, IntPtr.Zero);
            return result;
        }

        private static List<string> VisibleTitles()
        {
            var titles = new List<string>();
            FindTop(delegate(string title, IntPtr unused) { titles.Add(title); return false; });
            return titles;
        }

        private static string Title(IntPtr h)
        {
            var text = new StringBuilder(256);
            GetWindowText(h, text, text.Capacity);
            return text.ToString();
        }

        private static string ReadText(IntPtr handle, int limit)
        {
            var text = new StringBuilder(limit);
            UIntPtr result;
            GetControlText(handle, 0x000D, (UIntPtr)text.Capacity, text, 2, 500, out result);
            return text.ToString();
        }

        private static IntPtr Button(IntPtr parent, string label)
        {
            return Child(parent, label, delegate(IntPtr h) { return ReadText(h, 256) == label; });
        }

        private static IntPtr InputControl(IntPtr parent, string classKey)
        {
            return Child(parent, classKey, delegate(IntPtr h)
            {
                var name = new StringBuilder(160);
                GetClassName(h, name, name.Capacity);
                string nativeClass = name.ToString();
                return nativeClass.IndexOf(classKey, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    nativeClass.Equals(classKey.Trim('.'), StringComparison.OrdinalIgnoreCase);
            });
        }

        private static IntPtr Child(IntPtr parent, string description, Predicate<IntPtr> match)
        {
            return WaitHandle("the visible " + description + " control", delegate
            {
                IntPtr result = IntPtr.Zero;
                EnumChildWindows(parent, delegate(IntPtr h, IntPtr unused)
                {
                    if (!IsWindowVisible(h) || !match(h)) return true;
                    result = h;
                    return false;
                }, IntPtr.Zero);
                return result;
            });
        }

        private static void Invoke(IntPtr parent, string label)
        {
            IntPtr h = Button(parent, label);
            Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
            IAccessible button;
            int hr = AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref iid, out button);
            Marshal.ThrowExceptionForHR(hr);
            if (button == null) throw new Exception("The " + label + " control has no accessibility object.");
            try { button.accDoDefaultAction(0); }
            finally { if (Marshal.IsComObject(button)) Marshal.ReleaseComObject(button); }
        }
    }
}
