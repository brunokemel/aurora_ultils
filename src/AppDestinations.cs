using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace AuroraDock
{
    internal sealed class AppDestination
    {
        public string Title, Target, Arguments, WorkingDirectory;
        public void Open()
        {
            Process.Start(new ProcessStartInfo(Target, Arguments ?? "")
            { UseShellExecute = true, WorkingDirectory = WorkingDirectory ?? "" });
        }
    }

    // Reads the application's published Shell links. Never writes to its Jump List.
    internal static class AppDestinations
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface ILink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int count, IntPtr data, uint flags);
            void GetIDList(out IntPtr id); void SetIDList(IntPtr id);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int count);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int count);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int count);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetHotkey(out short value); void SetHotkey(short value);
            void GetShowCmd(out int value); void SetShowCmd(int value);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int count, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string text, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string text, uint reserved);
            void Resolve(IntPtr owner, uint flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string text);
        }
        [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPersistStream
        {
            void GetClassID(out Guid id); [PreserveSig] int IsDirty();
            void Load(IStream stream); void Save(IStream stream, bool clear); void GetSizeMax(out long size);
        }
        [StructLayout(LayoutKind.Sequential)] struct Key
        {
            public Guid Format; public uint Id;
            public Key(string format, uint id) { Format = new Guid(format); Id = id; }
        }
        [StructLayout(LayoutKind.Explicit, Size = 24)] struct Value
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Pointer;
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore
        {
            void GetCount(out uint count); void GetAt(uint index, out Key key);
            void GetValue(ref Key key, out Value value); void SetValue(ref Key key, ref Value value); void Commit();
        }
        [ComImport, Guid("3C594F9F-9F30-47A1-979A-C9E83D3D0A06"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDocumentLists
        {
            void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id);
            void GetList(int type, uint count, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IObjectArray items);
        }
        [ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IObjectArray
        {
            void GetCount(out uint count);
            void GetAt(uint index, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object item);
        }
        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr value);
            void GetParent(out IShellItem parent); void GetDisplayName(uint kind, out IntPtr name);
            void GetAttributes(uint mask, out uint attributes); void Compare(IShellItem item, uint hint, out int order);
        }
        [DllImport("shlwapi.dll")] static extern IStream SHCreateMemStream(byte[] data, uint length);
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref Value value);
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IPropertyStore store);
        static void Release(object value) { if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
        static string Property(object value, Key key)
        {
            var store = value as IPropertyStore; if (store == null) return "";
            Value result; store.GetValue(ref key, out result);
            try { return result.Type == 31 && result.Pointer != IntPtr.Zero ? Marshal.PtrToStringUni(result.Pointer) : ""; }
            finally { PropVariantClear(ref result); }
        }
        static readonly Key AppId = new Key("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);
        static readonly Key Title = new Key("F29F85E0-4FF9-1068-AB91-08002B27B3D9", 2);
        internal static object CreateLink() { return new ShellLink(); }
        internal static AppDestination ReadLink(object value)
        {
            var link = value as ILink; if (link == null) return null;
            var target = new StringBuilder(32768); var arguments = new StringBuilder(32768);
            var description = new StringBuilder(1024); var directory = new StringBuilder(32768);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 4); link.GetArguments(arguments, arguments.Capacity);
            link.GetDescription(description, description.Capacity); link.GetWorkingDirectory(directory, directory.Capacity);
            if (target.Length == 0) return null;
            string title = Property(value, Title);
            return new AppDestination { Target = Environment.ExpandEnvironmentVariables(target.ToString()), Arguments = arguments.ToString(),
                WorkingDirectory = directory.ToString(), Title = String.IsNullOrWhiteSpace(title) ? (description.Length > 0 ? description.ToString() : Path.GetFileNameWithoutExtension(target.ToString())) : title };
        }
        static object LoadShortcut(string path)
        {
            object link = new ShellLink();
            try { ((IPersistFile)link).Load(path, 0); return link; } catch { Release(link); throw; }
        }
        static readonly Dictionary<string, string> resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal static string ResolveTarget(string target)
        {
            if (!String.Equals(Path.GetExtension(target), ".lnk", StringComparison.OrdinalIgnoreCase)) return Environment.ExpandEnvironmentVariables(target ?? "");
            string path; lock (resolved) { if (resolved.TryGetValue(target, out path)) return path; }
            object link = null;
            try { link = LoadShortcut(target); var item = ReadLink(link); path = item == null ? target : item.Target; }
            catch (Exception e) { if (!Unavailable(e)) throw; path = target; }
            finally { Release(link); }
            lock (resolved) { resolved[target] = path; } return path;
        }
        static bool Unavailable(Exception e)
        { return e is COMException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException; }
        internal static List<AppDestination> ReadCustom(byte[] data, string target)
        {
            var items = new List<AppDestination>();
            byte[] signature = { 76, 0, 0, 0, 1, 20, 2, 0, 0, 0, 0, 0, 192, 0, 0, 0, 0, 0, 0, 70 };
            for (int offset = 0; offset <= data.Length - 76 && items.Count < 40; offset++)
            {
                if (data[offset] != 76 || !signature.Select((b, i) => b == data[offset + i]).All(b => b)) continue;
                object link = null; IStream stream = null;
                try
                {
                    var bytes = new byte[data.Length - offset]; Buffer.BlockCopy(data, offset, bytes, 0, bytes.Length);
                    stream = SHCreateMemStream(bytes, (uint)bytes.Length); if (stream == null) continue;
                    link = new ShellLink(); ((IPersistStream)link).Load(stream);
                    var item = ReadLink(link);
                    if (item != null && String.Equals(item.Target, target, StringComparison.OrdinalIgnoreCase)) items.Add(item);
                }
                catch (Exception e) { if (!Unavailable(e)) throw; }
                finally { Release(link); Release(stream); }
            }
            return items;
        }
        internal static List<AppDestination> Read(string target, IntPtr window)
        {
            var result = new List<AppDestination>(); object shortcut = null; IPropertyStore store = null; object lists = null; IObjectArray array = null;
            try
            {
                string id = "";
                if (String.Equals(Path.GetExtension(target), ".lnk", StringComparison.OrdinalIgnoreCase))
                { shortcut = LoadShortcut(target); id = Property(shortcut, AppId); }
                if (String.IsNullOrEmpty(id) && window != IntPtr.Zero)
                {
                    Guid iid = typeof(IPropertyStore).GUID;
                    if (SHGetPropertyStoreForWindow(window, ref iid, out store) >= 0) id = Property(store, AppId);
                }
                if (!String.IsNullOrEmpty(id))
                {
                    lists = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("86BEC222-30F2-47E0-9F25-60D11CD75C28")));
                    var documents = (IDocumentLists)lists; documents.SetAppID(id); Guid iid = typeof(IObjectArray).GUID;
                    documents.GetList(0, 12, ref iid, out array); uint count; array.GetCount(out count);
                    for (uint i = 0; i < Math.Min(count, 12); i++)
                    {
                        object item = null;
                        try
                        {
                            Guid unknown = new Guid("00000000-0000-0000-C000-000000000046"); array.GetAt(i, ref unknown, out item);
                            var destination = ReadLink(item);
                            var shellItem = item as IShellItem;
                            if (destination == null && shellItem != null)
                            {
                                IntPtr path = IntPtr.Zero, name = IntPtr.Zero;
                                try { shellItem.GetDisplayName(0x80028000, out path); shellItem.GetDisplayName(0, out name);
                                    destination = new AppDestination { Target = Marshal.PtrToStringUni(path), Title = Marshal.PtrToStringUni(name) }; }
                                finally { Marshal.FreeCoTaskMem(path); Marshal.FreeCoTaskMem(name); }
                            }
                            if (destination != null)
                            {
                                // A document must reopen in the selected application, even if another app owns its extension.
                                if (!String.Equals(Path.GetExtension(destination.Target), ".exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    string document = destination.Target;
                                    destination.Target = ResolveTarget(target); destination.Arguments = "\"" + document + "\"";
                                }
                                result.Add(destination);
                            }
                        }
                        catch (Exception e) { if (!Unavailable(e)) throw; }
                        finally { Release(item); }
                    }
                }
            }
            catch (Exception e) { if (!Unavailable(e)) throw; }
            finally { Release(array); Release(lists); Release(store); Release(shortcut); }
            string executable = ResolveTarget(target);
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Recent\CustomDestinations");
            try
            {
                if (Directory.Exists(folder))
                    foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*.customDestinations-ms").OrderByDescending(f => f.LastWriteTimeUtc).Take(128))
                    {
                        if (file.Length > 4 * 1024 * 1024) continue;
                        try { using (var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            using (var buffer = new MemoryStream()) { stream.CopyTo(buffer); result.AddRange(ReadCustom(buffer.ToArray(), executable)); } }
                        catch (Exception e) { if (!Unavailable(e)) throw; }
                    }
            }
            catch (Exception e) { if (!Unavailable(e)) throw; }
            return result.GroupBy(d => d.Target + "\n" + d.Arguments, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Take(24).ToList();
        }
    }
}
