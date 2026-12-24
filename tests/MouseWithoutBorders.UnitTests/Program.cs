using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.Library.Utilities;
using MouseWithoutBorders.Class;
using MouseWithoutBorders.Core;
using Clipboard = MouseWithoutBorders.Core.Clipboard;
using AppSettings = MouseWithoutBorders.Class.Settings;

namespace MouseWithoutBorders.UnitTests;

// Offline, no UI, SendInput, user config, real clipboard or network required.
internal static partial class Program
{
    private static int Main()
    {
        Action[] tests =
        [
            WireLayout, PeerDeduplication, ClipboardInterleaving, ClipboardBoundaries,
            ClipboardText, BlockedSettingsWriter,
        ];

        int failed = 0;
        foreach (Action test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"FAIL {test.Method.Name} {ex}");
                failed++;
            }
        }

        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool condition, string reason = null)
    {
        if (!condition)
        {
            throw new InvalidOperationException(reason ?? "Unexpected result");
        }
    }

    private static void WireLayout()
    {
        Check(Marshal.SizeOf<DATA>() == 64 && Marshal.SizeOf<MessagePacket>() == 64);
        var data = new DATA { Id = int.MinValue, Src = (ID)123, Des = ID.ALL, MachineName = "DWB-TEST" };
        data.Md = new MOUSEDATA { X = -100015, Y = 100065, WheelDelta = -120, dwFlags = WM.WM_MOUSEMOVE };
        foreach (PackageType type in new[] { PackageType.Mouse, PackageType.Keyboard, PackageType.Heartbeat, PackageType.ClipboardImage, PackageType.Matrix | PackageType.MatrixSwapFlag, PackageType.NextMachine })
        {
            data.Type = type;
            if (type == PackageType.Keyboard)
            {
                data.DateTime = 0x1_0000_0001L;
                data.Kd = new KEYBDDATA { wVk = 65, dwFlags = 128 };
            }

            int length = type is PackageType.Mouse or PackageType.Keyboard or PackageType.NextMachine ? 32 : 64;
            byte[] expected = new byte[64];
            var pinned = GCHandle.Alloc(expected, GCHandleType.Pinned);
            try
            {
                Marshal.StructureToPtr(data, pinned.AddrOfPinnedObject(), false);
            }
            finally
            {
                pinned.Free();
            }

            byte[] actual = new byte[64];
            Array.Fill(actual, (byte)0xA5);
            MessagePacket snapshot = data.Packet;
            data.Id++;
            Check(snapshot.WriteTo(actual) == length);
            Check(expected.AsSpan(0, length).SequenceEqual(actual.AsSpan(0, length)), type.ToString());
            Check(length == 64 || actual[32] == 0xA5);
            DATA copy = new(actual[..length]);
            Check(copy.Id == snapshot.Id && copy.Bytes.SequenceEqual(expected[..length]));
        }
    }

    private static void PeerDeduplication()
    {
        PeerSession a = new(), b = new();
        MessagePacket key = new() { Id = 500, Type = PackageType.Keyboard };
        Check(a.Accept(key, 0) && b.Accept(key, 0));
        var move = new MessagePacket { Type = PackageType.Mouse, Md = new() { dwFlags = WM.WM_MOUSEMOVE } };
        for (int i = 0; i < 6000; i++)
        {
            move.Id = 1000 + i;
            Check(a.Accept(move, i));
        }

        Check(!a.Accept(key, 6001) && !a.Accept(move, 6001));
        Check(a.Accept(key, 10000));
        foreach (int id in new[] { int.MaxValue, int.MinValue, -1, 0 })
        {
            key.Id = id;
            Check(a.Accept(key, 10001) && !a.Accept(key, 10001));
        }

        Check(new PeerSession().Accept(key, 10001));
    }

    private static void ClipboardInterleaving()
    {
        var peer = new PeerSession();
        var a = new ClipboardAssembler();
        var b = new ClipboardAssembler();
        int id = 0;
        foreach (int count in new[] { 0, 100, 101, 1000 })
        {
            MessagePacket fragment = new() { Type = PackageType.ClipboardText, Id = ++id };
            fragment.SetFragment([1, 2, 3]);
            a.Append(fragment, 0, 1);
            b.Append(fragment, 0, 1);
            for (int i = 0; i < count; i++)
            {
                MessagePacket move = new() { Type = PackageType.Mouse, Md = new() { dwFlags = WM.WM_MOUSEMOVE }, Id = ++id };
                Check(peer.Accept(move, 1) && !peer.Accept(move, 1));
            }

            fragment.Id = ++id;
            fragment.SetFragment([7, 8, 9]);
            a.Append(fragment, 2, 1);
            b.Append(fragment, 2, 1);
            MessagePacket end = new() { Type = PackageType.ClipboardDataEnd, Id = ++id };
            using var first = a.Complete(3, 1, out bool image);
            using var other = b.Complete(3, 1, out _);
            Check(first.Length == 96 && !image && first.GetBuffer()[48] == 7 && first.GetBuffer()[51] == 0);
            Check(other.Length == 96 && peer.Accept(end, 3) && !peer.Accept(end, 3));
            Check(a.Complete(4, 1, out _) == null);
        }
    }

    private static void ClipboardBoundaries()
    {
        var assembler = new ClipboardAssembler();
        MessagePacket fragment = new() { Type = PackageType.ClipboardImage };
        int frames = ClipboardAssembler.MaxWireBytes / ClipboardAssembler.FragmentSize;
        Check(frames == 21846);
        for (int i = 0; i < frames; i++)
        {
            assembler.Append(fragment, i, 1);
        }

        using var full = assembler.Complete(frames, 1, out bool image);
        Check(full.Length == frames * 48 && image);
        for (int i = 0; i < frames + 2; i++)
        {
            assembler.Append(fragment, i, 1);
        }

        Check(assembler.Complete(frames + 3, 1, out _) == null);
        assembler.Append(fragment, 0, 1);
        Check(assembler.Complete(30000, 1, out _) == null);
        assembler.Append(fragment, 0, 1);
        Check(assembler.Complete(1, 2, out _) == null);
        assembler.Append(fragment, 0, 1);
        fragment.Type = PackageType.ClipboardText;
        assembler.Append(fragment, 1, 1);
        assembler.Append(fragment, 2, 1);
        Check(assembler.Complete(3, 1, out _) == null);
        assembler.Append(fragment, 4, 1);
        assembler.Reset();
        Check(assembler.Complete(5, 1, out _) == null);
    }

    private static void ClipboardText()
    {
        string text = "TXT" + new string('中', 512003) + "🙂 end";
        using var compressed = new MemoryStream();
        using (DeflateStream zip = new(compressed, CompressionMode.Compress, leaveOpen: true))
        {
            zip.Write(Encoding.Unicode.GetBytes(text));
        }

        compressed.Write(new byte[47]);
        Check(Clipboard.DecodeText(compressed) == text);
    }

    private static void BlockedSettingsWriter()
    {
        var io = new MemorySettings();
        var model = new MouseWithoutBordersSettings();
        model.Properties.MachineID.Value = 123;
        var settings = new AppSettings(new SettingsUtils(io), model, new PassthroughPairingKeyCodec());
        var initial = settings.Input;
        settings.SaveSettings();
        try
        {
            Check(io.Entered.Wait(5000), "Writer did not start");
            var read = Task.Factory.StartNew(() =>
            {
                Check(settings.EasyMouse == initial.EasyMouse && settings.MoveMouseRelatively == initial.MoveMouseRelatively);
                Check(settings.DrawMouse == initial.DrawMouse && settings.HideMouse == initial.HideMouse);
                Check(settings.TransferFile == initial.TransferFile && settings.BlockMouseAtCorners == initial.BlockMouseAtCorners);
                Check(settings.MatrixOneRow == initial.MatrixOneRow && settings.MatrixCircle == initial.MatrixCircle);
                Check(settings.MachineId == 123);
                settings.DrawMouse = !initial.DrawMouse;
                Check(settings.Input.DrawMouse != initial.DrawMouse);
                settings.MachineId = 321;
                Check(settings.MachineId == 321);
            }, TaskCreationOptions.LongRunning);
            Check(read.Wait(1500), "Settings access waited on a blocked disk write");
        }
        finally
        {
            io.Release.Set();
        }

        settings.FlushPendingSaves(5000);
        Check(new SettingsUtils(io).DeserializeSettings<MouseWithoutBordersSettings>(io.Json).Properties.MachineID.Value == 321);
    }

    private sealed class MemorySettings : IIOProvider
    {
        internal readonly ManualResetEventSlim Entered = new();
        internal readonly ManualResetEventSlim Release = new();
        internal string Json;

        public void WriteAllText(string path, string content)
        {
            Entered.Set();
            Check(Release.Wait(10000));
            Json = content;
        }

        public string ReadAllText(string path) => Json;
        public bool FileExists(string path) => true;
        public bool DirectoryExists(string path) => true;
        public bool CreateDirectory(string path) => throw new NotSupportedException();
        public void DeleteDirectory(string path) => throw new NotSupportedException();
    }
}
