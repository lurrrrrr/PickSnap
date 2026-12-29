using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.VisualBasic.FileIO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ScreenLine
{
    internal sealed class SavedState
    {
        public bool CollectClipboard { get; set; }
        public bool CollectTextClipboard { get; set; }
        public bool AutoHang { get; set; }
        public bool HoverPreview { get; set; }
        // 关闭后鼠标移到屏幕顶部不再自动展开，仍可用 Ctrl+Alt+T 或托盘图标显示（默认关闭本项 = 悬停展开可用）。
        public bool NoHoverReveal { get; set; }
        public string RevealZone { get; set; }
        public int RevealDelayMs { get; set; }
        public uint ToggleModifiers { get; set; }
        public uint ToggleKey { get; set; }
        public bool PauseCollection { get; set; }
        public bool CollectScreenshotFiles { get; set; }
        public int ImageCollectionVersion { get; set; }
        public string DataRoot { get; set; }
        public string Theme { get; set; }
        // 界面配色：auto（跟随系统）/ light / dark
        public string AppTheme { get; set; }
        public string DisplayDevice { get; set; }
        // 被拖动过的夹子在绳子上的位置（图片路径 → 内容坐标 X）。没记录的沿用默认均分排列。
        public Dictionary<string, double> CardOffsets { get; set; }
        public string LastUpdateNotification { get; set; }
        // 用户点「跳过此版本」记录的版本号：自动检查不再提醒它，直到出现更新的版本；手动检查仍然可见。
        public string SkippedUpdate { get; set; }
        // 上次「成功连上 GitHub」时确认的线上最新版本号与时间。检查失败（限流/超时）时
        // 用它说明「上次确认过你已是最新版」，而不是把所有失败都说成连接不上。
        public string LastConfirmedVersion { get; set; }
        public string LastConfirmedAt { get; set; }
        public string LastUpdateCheckUtc { get; set; }
        public string LastUpdateAttemptUtc { get; set; }
        public string LastUpdateError { get; set; }
        public uint CaptureModifiers { get; set; }
        public uint CaptureKey { get; set; }
        // 旧图自动清理：首次使用默认开启，已有设置保持原选择。收集文件夹内的过期副本进回收站。
        public bool AutoPurge { get; set; }
        // 保留最近多少天的截图：配合上面的开关使用，默认 7 天。
        public int AutoPurgeDays { get; set; }
        public List<string> Images { get; set; }
        public List<string> Collection { get; set; }
        public List<TextItem> Texts { get; set; }

        public SavedState() { Images = new List<string>(); Collection = new List<string>(); Texts = new List<TextItem>(); CardOffsets = new Dictionary<string, double>(); CollectClipboard = true; CollectScreenshotFiles = true; RevealZone = "full"; RevealDelayMs = 450; ToggleModifiers = 3; ToggleKey = (uint)'T'; Theme = "classic"; AppTheme = "auto"; AutoHang = true; HoverPreview = true; AutoPurge = true; AutoPurgeDays = 7; CaptureModifiers = 3; CaptureKey = (uint)'S'; }
    }

    internal sealed class StateStore
    {
        public static string DefaultRoot { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"); } }

        // 卸载时选择「保留数据」的话，卸载脚本会把 data 暂存到 %LOCALAPPDATA%\PickSnap\Data，
        // 安装目录因此可以整个删掉。这里在标准安装目录启动且自己还没有 data 时把它迁回来，
        // 保证任何时刻最多只有一份生效的数据：卸载后暂存一份，装回后那一份回到程序里。
        // 便携运行不领养——便携用户的数据跟着自己的文件夹走。
        public static void AdoptStagedData()
        {
            try
            {
                string root = DefaultRoot;
                if (Directory.Exists(root)) return;
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string install = Path.Combine(local, "Programs", "PickSnap") + "\\";
                string baseDirectory = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
                if (!baseDirectory.EndsWith("\\")) baseDirectory += "\\";
                if (!string.Equals(baseDirectory, install, StringComparison.OrdinalIgnoreCase)) return;
                string staged = Path.Combine(local, "PickSnap", "Data");
                if (!Directory.Exists(staged)) return;
                Directory.Move(staged, root);
            }
            catch (Exception) { /* 迁移失败不阻断启动：照常使用自己的（空）data。 */ }
        }

        public readonly string Root;
        public readonly string Inbox;
        public SavedState State { get; private set; }
        public string RecoveryNotice { get; private set; }
        bool recovered;
        // 首次启动（尚无 state.json）：用于触发一次性动作（如在桌面创建快捷方式）。
        public bool FreshInstall { get; private set; }
        readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        readonly string file;

        public StateStore(string root)
        {
            Root = Path.GetFullPath(root);
            Inbox = Path.Combine(Root, "Captures");
            file = Path.Combine(Root, "state.json");
            FreshInstall = !File.Exists(file);
            State = new SavedState();
            if (!File.Exists(file)) return;
            try
            {
                State = ReadSavedState(file);
                if (State.Images == null) State.Images = new List<string>();
                if (State.Collection == null) State.Collection = new List<string>();
                if (State.Texts == null) State.Texts = new List<TextItem>();
                if (State.CardOffsets == null) State.CardOffsets = new Dictionary<string, double>();
                if (State.RevealDelayMs < 150 || State.RevealDelayMs > 2000) State.RevealDelayMs = 450;
                if (string.IsNullOrEmpty(State.AppTheme)) State.AppTheme = "auto";
                if (State.AutoPurgeDays <= 0) State.AutoPurgeDays = 7;
            }
            catch (ArgumentException ex) { Recover(ex); }
            catch (InvalidOperationException ex) { Recover(ex); }
            catch (FormatException ex) { Recover(ex); }
            catch (OverflowException ex) { Recover(ex); }
            catch (IOException ex) { Recover(ex); }
            catch (UnauthorizedAccessException ex) { Recover(ex); }
            NormalizeAndRelocate();
        }

        SavedState ReadSavedState(string path)
        {
            var fields = serializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(path, Encoding.UTF8));
            if (fields == null) throw new FormatException("配置内容为空。");
            var saved = serializer.ConvertToType<SavedState>(fields);
            // 旧配置中缺少字段时沿用旧默认值，避免升级意外开启清理。
            if (!fields.ContainsKey("AutoPurge")) saved.AutoPurge = false;
            if (!fields.ContainsKey("RevealZone")) saved.RevealZone = "center";
            return saved;
        }

        void Recover(Exception error)
        {
            Log(error); recovered = true;
            try { File.Copy(file, file + ".damaged-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")); } catch { }
            try
            {
                State = ReadSavedState(file + ".bak");
                if (State == null) throw new InvalidDataException("配置备份为空。");
                RecoveryNotice = "配置损坏，已恢复上一份备份。损坏文件已留存。";
            }
            catch (Exception backupError) { Log(backupError); State = new SavedState { AutoPurge = false }; RecoveryNotice = "配置无法读取，已保留原文件。图片仍在收集文件夹中，文字可从配置备份恢复。"; }
        }

        void NormalizeAndRelocate()
        {
            if (State.PauseCollection)
            {
                State.CollectScreenshotFiles = State.CollectClipboard = State.CollectTextClipboard = false;
                State.PauseCollection = false;
            }
            if (State.ImageCollectionVersion < 1)
            {
                State.CollectClipboard = State.CollectClipboard || State.CollectScreenshotFiles;
                State.ImageCollectionVersion = 1;
            }
            State.CollectScreenshotFiles = State.CollectClipboard; State.AutoHang = true;
            if (State.Images == null) State.Images = new List<string>();
            if (State.Collection == null) State.Collection = new List<string>();
            if (State.Texts == null) State.Texts = new List<TextItem>();
            if (State.CardOffsets == null) State.CardOffsets = new Dictionary<string, double>();
            State.Images.RemoveAll(string.IsNullOrEmpty);
            State.Collection.RemoveAll(string.IsNullOrEmpty);
            State.Texts.RemoveAll(item => item == null || item.Content == null);
            // 保护置顶上限不变量：即使旧存档或手工修改超过 MaxPinned，也只保留前 MaxPinned 条置顶。
            int pinnedCount = 0;
            foreach (var text in State.Texts)
            {
                if (!text.IsPinned) continue;
                if (++pinnedCount > TextCollection.MaxPinned) text.IsPinned = false;
            }
            if (string.IsNullOrEmpty(State.DataRoot))
            {
                foreach (string path in State.Collection.Concat(State.Images).Where(p => !string.IsNullOrEmpty(p)))
                {
                    try
                    {
                        var parent = new DirectoryInfo(Path.GetDirectoryName(path));
                        if (!File.Exists(path) && parent.Name.Equals("Captures", StringComparison.OrdinalIgnoreCase) && parent.Parent != null
                            && parent.Parent.Name.Equals("data", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(Inbox, Path.GetFileName(path)))) { State.DataRoot = parent.Parent.FullName; break; }
                    }
                    catch (ArgumentException) { }
                    catch (NotSupportedException) { }
                }
            }
            if (string.IsNullOrEmpty(State.DataRoot) || FileRules.SameFile(State.DataRoot, Root)) return;
            string oldInbox = Path.Combine(State.DataRoot, "Captures");
            Func<string, string> move = path => {
                if (string.IsNullOrEmpty(path)) return path;
                string target = Path.Combine(Inbox, Path.GetFileName(path));
                return FileRules.IsInside(path, oldInbox) && File.Exists(target) ? target : path;
            };
            State.Images = State.Images.Where(p => !string.IsNullOrEmpty(p)).Select(move).ToList();
            State.Collection = State.Collection.Where(p => !string.IsNullOrEmpty(p)).Select(move).ToList();
            State.CardOffsets = State.CardOffsets.GroupBy(p => move(p.Key), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Last().Value, StringComparer.OrdinalIgnoreCase);
        }

        public void Save()
        {
            Directory.CreateDirectory(Root);
            string temporary = file + ".tmp";
            State.DataRoot = Root;
            File.WriteAllText(temporary, serializer.Serialize(State), new UTF8Encoding(false));
            FileRules.Commit(temporary, file, recovered ? null : file + ".bak");
            recovered = false;
        }

        string lastError;
        DateTime lastErrorUtc;

        public void Log(Exception error)
        {
            // 同一条错误 5 秒内只记一次：剪贴板被外部程序高频污染时会瞬间产生几十万条
            // 相同异常，曾把 error.log 刷到 758MB。
            string body = error.ToString();
            if (body == lastError && (DateTime.UtcNow - lastErrorUtc).TotalSeconds < 5) return;
            lastError = body; lastErrorUtc = DateTime.UtcNow;
            try
            {
                Directory.CreateDirectory(Root);
                string file = Path.Combine(Root, "error.log");
                // 日志轮转：超过 1MB 只保留末尾 128KB，日志永远不会占用可观空间。
                var info = new FileInfo(file);
                if (info.Exists && info.Length > 1024 * 1024)
                {
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        if (stream.Length > 128 * 1024) stream.Seek(-128 * 1024, SeekOrigin.End);
                        string tail;
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                        {
                            reader.ReadLine(); // 丢掉可能被截断的半行
                            tail = reader.ReadToEnd();
                        }
                        File.WriteAllText(file, tail, new UTF8Encoding(false));
                    }
                }
                File.AppendAllText(file, DateTime.Now.ToString("s") + " " + error + Environment.NewLine);
            }
            catch { } // 记日志失败绝不能拖垮主流程
        }
    }

    internal sealed class TextItem : System.ComponentModel.INotifyPropertyChanged
    {
        public string Id { get; set; }
        string content;
        public string Content
        {
            get { return content; }
            set
            {
                if (content == value) return;
                content = value;
                if (PropertyChanged != null) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("Content"));
            }
        }
        DateTime createdUtc;
        public DateTime CreatedUtc
        {
            get { return createdUtc; }
            set
            {
                if (createdUtc == value) return;
                createdUtc = value;
                if (PropertyChanged != null) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("CreatedUtc"));
            }
        }
        bool pinned;
        public bool IsPinned
        {
            get { return pinned; }
            set { if (pinned == value) return; pinned = value; if (PropertyChanged != null) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("IsPinned")); }
        }
        bool marked;
        [System.Web.Script.Serialization.ScriptIgnore]
        public bool IsMarked
        {
            get { return marked; }
            set { if (marked == value) return; marked = value; if (PropertyChanged != null) PropertyChanged(this, new System.ComponentModel.PropertyChangedEventArgs("IsMarked")); }
        }
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }

    internal sealed class TextCollection
    {
        public const int MaxItems = 100;
        public const int MaxPinned = 50;
        public readonly StateStore Store;
        public readonly TextEditHistory History;
        public List<TextItem> Items { get { return Store.State.Texts; } }
        public event Action Changed;

        public TextCollection(StateStore store) { Store = store; History = new TextEditHistory(this); }

        public bool CollectClipboard
        {
            get { return Store.State.CollectTextClipboard; }
            set
            {
                bool previous = CollectClipboard;
                if (previous == value) return;
                Store.State.CollectTextClipboard = value;
                try { Store.Save(); }
                catch { Store.State.CollectTextClipboard = previous; throw; }
                if (Changed != null) Changed();
            }
        }

        void TrimToLimit(HashSet<string> protectedIds = null)
        {
            // 先收敛置顶数量到 MaxPinned，保证未置顶淘汰位永远存在且总数严格不超过 MaxItems。
            int pinnedCount = Items.Count(i => i.IsPinned);
            if (pinnedCount > MaxPinned)
            {
                for (int i = Items.Count - 1; i >= 0 && pinnedCount > MaxPinned; i--)
                {
                    if (!Items[i].IsPinned) continue;
                    if (protectedIds != null && protectedIds.Contains(Items[i].Id)) continue;
                    Items[i].IsPinned = false;
                    pinnedCount--;
                }
            }
            while (Items.Count > MaxItems)
            {
                int victim = Items.FindLastIndex(i => !i.IsPinned && (protectedIds == null || !protectedIds.Contains(i.Id)));
                if (victim < 0) victim = Items.FindLastIndex(i => protectedIds == null || !protectedIds.Contains(i.Id));
                if (victim < 0) break;
                Items.RemoveAt(victim);
            }
        }

        public bool TogglePin(TextItem item)
        {
            if (item == null || !Items.Contains(item)) return false;
            bool previous = item.IsPinned;
            if (!previous && Items.Count(i => i.IsPinned) >= MaxPinned) return false;
            item.IsPinned = !previous;
            try { Store.Save(); }
            catch { item.IsPinned = previous; throw; }
            if (Changed != null) Changed();
            return true;
        }

        public TextItem AddNew(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;
            var previous = Items.ToArray();
            var added = new TextItem { Id = Guid.NewGuid().ToString("N"), Content = content, CreatedUtc = DateTime.UtcNow };
            Items.Insert(0, added);
            TrimToLimit(new HashSet<string> { added.Id });
            try { Store.Save(); }
            catch { Items.Clear(); Items.AddRange(previous); throw; }
            if (Changed != null) Changed();
            return added;
        }

        public TextItem Add(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return null;
            var existing = Items.Find(item => item.Content == content);
            if (existing != null)
            {
                // 再次复制已收集的同一条文字：把它提到最前面，时间也更新为这一次，
                // 这样列表始终按「最近复制」排序，而不是按「最早收集」。
                int index = Items.IndexOf(existing);
                if (index == 0) return existing;
                DateTime previousTime = existing.CreatedUtc;
                Items.RemoveAt(index);
                existing.CreatedUtc = DateTime.UtcNow;
                Items.Insert(0, existing);
                try { Store.Save(); }
                catch { Items.RemoveAt(0); existing.CreatedUtc = previousTime; Items.Insert(index, existing); throw; }
                if (Changed != null) Changed();
                return existing;
            }
            var previous = Items.ToArray();
            var added = new TextItem { Id = Guid.NewGuid().ToString("N"), Content = content, CreatedUtc = DateTime.UtcNow };
            Items.Insert(0, added);
            // 文字信封自动修剪：剪贴板文字是零碎内容，只保留最近 100 条（置顶便签保留）。
            TrimToLimit(new HashSet<string> { added.Id });
            try { Store.Save(); }
            catch { Items.Clear(); Items.AddRange(previous); throw; }
            if (Changed != null) Changed();
            return added;
        }

        public bool Update(TextItem item, string updated)
        {
            if (item == null || string.IsNullOrWhiteSpace(updated) || !Items.Contains(item)) return false;
            if (item.Content == updated) return true;
            string previous = item.Content;
            item.Content = updated;
            try { Store.Save(); }
            catch { item.Content = previous; throw; }
            if (Changed != null) Changed();
            return true;
        }

        public void Remove(TextItem item)
        {
            int index = Items.IndexOf(item);
            if (index < 0) return;
            Items.RemoveAt(index);
            try { Store.Save(); }
            catch { Items.Insert(index, item); throw; }
            if (Changed != null) Changed();
        }

        public void RemoveMany(IEnumerable<TextItem> selected)
        {
            var ids = new HashSet<string>(selected.Select(item => item.Id));
            var previous = Items.ToArray();
            if (Items.RemoveAll(item => ids.Contains(item.Id)) == 0) return;
            try { Store.Save(); }
            catch { Items.Clear(); Items.AddRange(previous); throw; }
            if (Changed != null) Changed();
        }

        // 删除但保留退路：返回被删的条目和它们原来的位置，撤销时原样插回去。
        // 文字只存在 state.json 这一份记录里，删错了没有回收站可以找，所以必须留这个口子。
        public List<KeyValuePair<int, TextItem>> RemoveUndoable(IEnumerable<TextItem> selected)
        {
            var ids = new HashSet<string>(selected.Select(item => item.Id));
            var removed = new List<KeyValuePair<int, TextItem>>();
            var previous = Items.ToArray();
            for (int index = Items.Count - 1; index >= 0; index--)
            {
                if (!ids.Contains(Items[index].Id)) continue;
                removed.Insert(0, new KeyValuePair<int, TextItem>(index, Items[index]));
                Items.RemoveAt(index);
            }
            if (removed.Count == 0) return removed;
            try { Store.Save(); }
            catch { Items.Clear(); Items.AddRange(previous); throw; }
            if (Changed != null) Changed();
            return removed;
        }

        public List<TextItem> Restore(List<KeyValuePair<int, TextItem>> removed)
        {
            var retained = new List<TextItem>();
            if (removed == null || removed.Count == 0) return retained;
            var previous = Items.ToArray();
            var previousPins = removed.ToDictionary(pair => pair.Value, pair => pair.Value.IsPinned);
            var protectedIds = new HashSet<string>(removed.Select(pair => pair.Value.Id));
            int pinnedCount = Items.Count(i => i.IsPinned);
            foreach (var entry in removed.OrderBy(pair => pair.Key))
            {
                if (entry.Value.IsPinned)
                {
                    if (pinnedCount >= MaxPinned) entry.Value.IsPinned = false;
                    else pinnedCount++;
                }
                int index = Math.Max(0, Math.Min(Items.Count, entry.Key));
                Items.Insert(index, entry.Value);
            }
            TrimToLimit(protectedIds);
            try { Store.Save(); }
            catch
            {
                Items.Clear(); Items.AddRange(previous);
                foreach (var pair in previousPins) pair.Key.IsPinned = pair.Value;
                throw;
            }
            foreach (var entry in removed) if (Items.Contains(entry.Value)) retained.Add(entry.Value);
            if (Changed != null) Changed();
            return retained;
        }
    }

    // 删除历史只保留在当前面板内。按原列表的相邻条目定位，逐条恢复也不会打乱顺序。
    internal sealed class TextEditHistory
    {
        sealed class Batch
        {
            internal TextItem[] Order;
            internal readonly List<TextItem> Pending = new List<TextItem>();
        }
        sealed class Recovery { internal Batch Batch; internal TextItem[] Items; }
        readonly TextCollection texts;
        readonly List<Batch> batches = new List<Batch>();
        readonly Stack<Recovery> redo = new Stack<Recovery>();
        internal TextEditHistory(TextCollection texts) { this.texts = texts; }
        internal int PendingCount { get { var batch = batches.LastOrDefault(b => b.Pending.Count > 0); return batch == null ? 0 : batch.Pending.Count; } }
        internal bool CanRedo { get { return redo.Count > 0; } }
        internal string[] NextRedoIds() { return redo.Count == 0 ? new string[0] : redo.Peek().Items.Select(i => i.Id).ToArray(); }
        internal void Forget(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            foreach (var batch in batches) batch.Pending.RemoveAll(item => item.Id == id);
            batches.RemoveAll(b => b.Pending.Count == 0);
            if (redo.Any(r => r.Items.Any(i => i.Id == id))) redo.Clear();
        }
        internal void Delete(TextItem[] items)
        {
            var batch = new Batch { Order = texts.Items.ToArray() };
            var removed = texts.RemoveUndoable(items);
            if (removed.Count == 0) return;
            batch.Pending.AddRange(removed.Select(pair => pair.Value)); batches.Add(batch); redo.Clear();
            if (batches.Count > 20) batches.RemoveAt(0);
        }
        internal int Undo(bool wholeBatch)
        {
            var batch = batches.LastOrDefault(b => b.Pending.Count > 0);
            if (batch == null) return 0;
            var items = wholeBatch ? batch.Pending.ToArray() : batch.Pending.Take(1).ToArray();
            var working = texts.Items.ToList(); var restore = new List<KeyValuePair<int, TextItem>>();
            foreach (var item in items)
            {
                if (working.Any(t => t.Id == item.Id)) continue;
                int original = Array.IndexOf(batch.Order, item);
                var next = batch.Order.Skip(original + 1).FirstOrDefault(t => working.Contains(t));
                var previous = batch.Order.Take(original).LastOrDefault(t => working.Contains(t));
                int index = next != null ? working.IndexOf(next) : previous != null ? working.IndexOf(previous) + 1 : working.Count;
                working.Insert(index, item); restore.Add(new KeyValuePair<int, TextItem>(index, item));
            }
            var retained = texts.Restore(restore);
            foreach (var item in items) batch.Pending.Remove(item);
            if (retained.Count > 0) redo.Push(new Recovery { Batch = batch, Items = retained.ToArray() });
            return retained.Count;
        }
        internal int Redo()
        {
            if (redo.Count == 0) return 0;
            var action = redo.Peek(); var removed = texts.RemoveUndoable(action.Items); redo.Pop();
            action.Batch.Pending.AddRange(removed.Select(p => p.Value));
            action.Batch.Pending.Sort((a, b) => Array.IndexOf(action.Batch.Order, a).CompareTo(Array.IndexOf(action.Batch.Order, b)));
            return removed.Count;
        }
    }

    internal static class FileRules
    {
        static readonly string[] extensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };

        public static void Commit(string temporary, string destination, string backup = null)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(destination)) File.Replace(temporary, destination, backup);
                    else File.Move(temporary, destination);
                    return;
                }
                catch (IOException error)
                {
                    int code = error.HResult & 65535;
                    if (attempt == 4 || (code != 32 && code != 33 && code != 1175)) throw;
                    // 索引或杀毒扫描短暂占用时重试，仍以原子替换保护已有文件。
                    System.Threading.Thread.Sleep(30);
                }
            }
        }

        public static bool IsImage(string path)
        {
            return extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }

        public static void AssertPlainTree(string path, string root)
        {
            string full = Path.GetFullPath(path), allowed = Path.GetFullPath(root);
            if (!SameFile(full, allowed) && !IsInside(full, allowed)) throw new IOException("文件路径超出允许的目录。");
            string ancestor = full;
            while (!string.IsNullOrEmpty(ancestor) && ancestor.Length >= allowed.Length)
            {
                if ((File.Exists(ancestor) || Directory.Exists(ancestor)) && (File.GetAttributes(ancestor) & FileAttributes.ReparsePoint) != 0) throw new IOException("目录包含链接，已停止文件操作。");
                ancestor = Path.GetDirectoryName(ancestor);
            }
            if (!Directory.Exists(full)) return;
            var pending = new Stack<string>(); pending.Push(full);
            while (pending.Count > 0)
                foreach (string child in Directory.EnumerateFileSystemEntries(pending.Pop()))
                {
                    var attributes = File.GetAttributes(child);
                    if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("目录包含链接，已停止文件操作。");
                    if ((attributes & FileAttributes.Directory) != 0) pending.Push(child);
                }
        }

        public static bool IsInside(string path, string directory)
        {
            string prefix = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        public static bool SameFile(string a, string b)
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
    }

    internal static class ClipboardRules
    {
        public const string OwnFormat = "PickSnap.OwnClipboard";
        internal static readonly KeyValuePair<string, string>[] EncodedFormats = {
            new KeyValuePair<string, string>("PNG", ".png"), new KeyValuePair<string, string>("image/png", ".png"),
            new KeyValuePair<string, string>("image/jpeg", ".jpg"), new KeyValuePair<string, string>("image/jpg", ".jpg"), new KeyValuePair<string, string>("image/jpe", ".jpg"),
            new KeyValuePair<string, string>("image/bmp", ".bmp"), new KeyValuePair<string, string>("image/gif", ".gif"),
            new KeyValuePair<string, string>("image/tiff", ".tiff"), new KeyValuePair<string, string>("image/tif", ".tiff")
        };
        static readonly string[] excluded = { "HTML Format", "UnicodeText", "Text", "System.String", "FileDrop", "Rich Text Format" };
        static readonly TimeSpan htmlTimeout = TimeSpan.FromMilliseconds(200);

        public static bool IsPlainImage(IEnumerable<string> formats)
        {
            var values = new HashSet<string>(formats, StringComparer.OrdinalIgnoreCase);
            return !values.Overlaps(excluded) && HasImage(values);
        }

        static bool HasImage(HashSet<string> formats)
        {
            return formats.Contains("Bitmap") || formats.Contains("DeviceIndependentBitmap") || formats.Contains("Format17")
                || EncodedFormats.Any(format => formats.Contains(format.Key));
        }

        public static bool IsImage(IDataObject data) { return IsImage(data, null); }

        public static bool IsImage(IDataObject data, string source)
        {
            string imageFile;
            return IsImage(data, source, out imageFile);
        }

        public static bool IsImage(IDataObject data, string source, out string imageFile)
        {
            imageFile = null;
            var formats = new HashSet<string>(data.GetFormats(), StringComparer.OrdinalIgnoreCase);
            if (formats.Contains(OwnFormat)) return false;
            if (IsPlainImage(formats)) return true;
            if (formats.Contains("FileDrop"))
            {
                bool captureApp = new[] { "Weixin", "WeChat", "QQ", "QQNT", "TIM", "QQScreenshot" }.Contains(source, StringComparer.OrdinalIgnoreCase);
                if (!captureApp || !HasImage(formats)
                    || formats.Contains("HTML Format") || formats.Contains("Rich Text Format")) return false;
                var files = data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length != 1 || !FileRules.IsImage(files[0])) return false;
                foreach (string format in new[] { "UnicodeText", "Text", "System.String" })
                {
                    if (!formats.Contains(format)) continue;
                    string text = data.GetData(format) as string;
                    if (!string.IsNullOrWhiteSpace(text) && !string.Equals(text.Trim(), files[0], StringComparison.OrdinalIgnoreCase)) return false;
                }
                imageFile = files[0]; return true;
            }
            if (formats.Contains("Rich Text Format") || !formats.Contains("HTML Format") || !HasImage(formats)) return false;
            string html = data.GetData(DataFormats.Html) as string;
            if (string.IsNullOrEmpty(html) || html.Length > 1024 * 1024) return false;
            const string start = "<!--StartFragment-->", end = "<!--EndFragment-->";
            int first = html.IndexOf(start, StringComparison.OrdinalIgnoreCase), last = html.IndexOf(end, StringComparison.OrdinalIgnoreCase);
            if (first >= 0 || last >= 0)
            {
                if (first < 0 || last < first + start.Length) return false;
                html = html.Substring(first + start.Length, last - first - start.Length);
            }
            else
            {
                int document = html.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
                if (document >= 0) html = html.Substring(document);
            }
            try
            {
                var options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
                html = Regex.Replace(html, @"<!--[\s\S]*?-->", "", options, htmlTimeout);
                const string tail = @"(?:[^'"">]|""[^""]*""|'[^']*')*";
                var images = Regex.Matches(html, @"<\s*img\b" + tail + @">", options, htmlTimeout);
                if (images.Count != 1) return false;
                string text = data.GetData(DataFormats.UnicodeText) as string ?? data.GetData(DataFormats.Text) as string ?? data.GetData("System.String") as string;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    var imageSource = Regex.Match(images[0].Value, @"\ssrc\s*=\s*(?:""(?<url>[^""]*)""|'(?<url>[^']*)'|(?<url>[^\s>]+))", options, htmlTimeout);
                    if (!imageSource.Success || !string.Equals(text.Trim(), WebUtility.HtmlDecode(imageSource.Groups["url"].Value), StringComparison.Ordinal)) return false;
                }
                html = html.Remove(images[0].Index, images[0].Length);
                html = Regex.Replace(html, @"<\s*/?\s*(?:html|body|div|span|p|a|figure|br)\b" + tail + @">", "", options, htmlTimeout);
                return string.IsNullOrWhiteSpace(WebUtility.HtmlDecode(html));
            }
            catch (RegexMatchTimeoutException) { return false; }
        }

    }

    internal sealed class ImageContent
    {
        static readonly LinkedList<ImageContent> cache = new LinkedList<ImageContent>();
        BitmapSource thumbnail;
        string backingPath;
        LinkedListNode<ImageContent> cacheNode;
        internal BitmapSource CachedThumbnail
        {
            get
            {
                if (!System.Threading.Monitor.TryEnter(cache)) return null;
                try { if (thumbnail != null) Touch(); return thumbnail; }
                finally { System.Threading.Monitor.Exit(cache); }
            }
        }
        public BitmapSource Thumbnail
        {
            get
            {
                string path;
                lock (cache)
                {
                    if (thumbnail != null) { Touch(); return thumbnail; }
                    path = backingPath;
                }
                BitmapSource loaded;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    loaded = MakeThumbnail(stream, PixelWidth, PixelHeight);
                lock (cache)
                {
                    if (thumbnail == null) thumbnail = loaded;
                    Touch(); return thumbnail;
                }
            }
        }
        public readonly string Fingerprint;
        public readonly int PixelWidth, PixelHeight;

        ImageContent(BitmapSource thumbnail, string fingerprint, int width, int height)
        {
            this.thumbnail = thumbnail;
            Fingerprint = fingerprint;
            PixelWidth = width;
            PixelHeight = height;
        }

        internal void BindFile(string path)
        {
            lock (cache) { backingPath = path; if (thumbnail != null) Touch(); }
        }

        internal ImageContent ForFile(string path)
        {
            lock (cache)
            {
                var image = backingPath != null && !FileRules.SameFile(backingPath, path)
                    ? new ImageContent(thumbnail, Fingerprint, PixelWidth, PixelHeight) : this;
                image.BindFile(path); return image;
            }
        }

        void Touch()
        {
            if (backingPath == null) return;
            if (cacheNode != null) cache.Remove(cacheNode);
            cacheNode = cache.AddLast(this);
            while (cache.Count > 64)
            {
                var evicted = cache.First.Value; cache.RemoveFirst();
                evicted.cacheNode = null; evicted.thumbnail = null;
            }
        }

        public static ImageContent Read(string path)
        {
            return Read(path, true);
        }

        public static ImageContent Read(string path, bool fingerprint)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length == 0 || stream.Length > 64L * 1024 * 1024) throw new InvalidDataException("Image file size is invalid");
                if (!fingerprint)
                {
                    var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                    if (frame.PixelWidth <= 0 || frame.PixelHeight <= 0 || (long)frame.PixelWidth * frame.PixelHeight > 80000000) throw new InvalidDataException("Image dimensions are invalid");
                    var metadata = new ImageContent(null, null, frame.PixelWidth, frame.PixelHeight); metadata.BindFile(path); return metadata;
                }
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    var image = Decode(memory.ToArray(), fingerprint); image.BindFile(path); return image;
                }
            }
        }

        public static ImageContent Decode(byte[] bytes)
        {
            return Decode(bytes, true);
        }

        static ImageContent Decode(byte[] bytes, bool fingerprint)
        {
            using (var memory = new MemoryStream(bytes))
            {
                var full = BitmapDecoder.Create(memory, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                if (full.PixelWidth <= 0 || full.PixelHeight <= 0 || (long)full.PixelWidth * full.PixelHeight > 80000000)
                    throw new InvalidDataException("Image dimensions are invalid");
                string hash = fingerprint ? HashPixels(full) : null;
                memory.Position = 0;
                return new ImageContent(MakeThumbnail(memory, full.PixelWidth, full.PixelHeight), hash, full.PixelWidth, full.PixelHeight);
            }
        }

        static BitmapSource MakeThumbnail(Stream stream, int width, int height)
        {
            var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.StreamSource = stream;
            if (width >= height) image.DecodePixelWidth = Math.Min(240, width); else image.DecodePixelHeight = Math.Min(240, height);
            image.EndInit();
            var color = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int stride = color.PixelWidth * 4; byte[] pixels = new byte[stride * color.PixelHeight];
            color.CopyPixels(pixels, stride, 0);
            var detached = BitmapSource.Create(color.PixelWidth, color.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            detached.Freeze(); return detached;
        }

        public static byte[] EncodeClipboard(BitmapSource image)
        {
            // 部分 Windows 位图的透明通道全为零，截图应按不透明图像保存。
            var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int stride = converted.PixelWidth * 4;
            byte[] rows = new byte[stride * Math.Min(32, converted.PixelHeight)];
            bool emptyAlpha = true;
            for (int y = 0; y < converted.PixelHeight && emptyAlpha; y += 32)
            {
                int height = Math.Min(32, converted.PixelHeight - y);
                converted.CopyPixels(new Int32Rect(0, y, converted.PixelWidth, height), rows, stride, 0);
                for (int i = 3; i < stride * height; i += 4)
                    if (rows[i] != 0) { emptyAlpha = false; break; }
            }
            if (emptyAlpha)
            {
                byte[] pixels = new byte[stride * converted.PixelHeight];
                converted.CopyPixels(pixels, stride, 0);
                for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
                image = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
            }
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            using (var memory = new MemoryStream()) { encoder.Save(memory); return memory.ToArray(); }
        }

        public static string HashPixels(BitmapSource image)
        {
            var color = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int stride = color.PixelWidth * 4;
            byte[] header = new byte[8];
            BitConverter.GetBytes(color.PixelWidth).CopyTo(header, 0);
            BitConverter.GetBytes(color.PixelHeight).CopyTo(header, 4);
            byte[] pixels = new byte[stride * Math.Min(32, color.PixelHeight)];
            using (var sha = SHA256.Create())
            {
                sha.TransformBlock(header, 0, header.Length, header, 0);
                for (int y = 0; y < color.PixelHeight; y += 32)
                {
                    int height = Math.Min(32, color.PixelHeight - y);
                    color.CopyPixels(new Int32Rect(0, y, color.PixelWidth, height), pixels, stride, 0);
                    sha.TransformBlock(pixels, 0, stride * height, pixels, 0);
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                return Convert.ToBase64String(sha.Hash);
            }
        }

        // 两张图的缩略图像素差异比例（0 表示完全相同，1 表示全不相同）。
        // 截图工具的编辑器每改动一笔都会把整张图重新写进剪贴板，靠这个比例判断是不是同一张截图的连续版本。
        public static double Difference(ImageContent left, ImageContent right)
        {
            if (left == null || right == null) return 1;
            if (left.PixelWidth != right.PixelWidth || left.PixelHeight != right.PixelHeight) return 1;
            BitmapSource a, b;
            try { a = left.Thumbnail; b = right.Thumbnail; }
            catch (IOException) { return 1; }
            catch (NotSupportedException) { return 1; }
            if (a == null || b == null || a.PixelWidth != b.PixelWidth || a.PixelHeight != b.PixelHeight) return 1;
            int stride = a.PixelWidth * 4;
            byte[] first = new byte[stride * a.PixelHeight], second = new byte[stride * b.PixelHeight];
            a.CopyPixels(first, stride, 0);
            b.CopyPixels(second, stride, 0);
            long changed = 0;
            for (int i = 0; i < first.Length; i += 4)
                if (Math.Abs(first[i] - second[i]) + Math.Abs(first[i + 1] - second[i + 1]) + Math.Abs(first[i + 2] - second[i + 2]) > 32) changed++;
            return (double)changed / (a.PixelWidth * a.PixelHeight);
        }

        // 截图工具的编辑器打开、切换工具栏、撤销时会往画布补一圈空白，尺寸会小幅变化（例如 1597x1126 → 1707x1126，高度不变）。
        // 这种情况不能按"尺寸不同就是新图"处理：按同一缩放比例解码（不是同一宽度，那会把内容压扁），
        // 再拿小的那张在大图里滑动找最吻合的位置，取最小差异。
        public static double DifferenceAcrossSizes(string path, int pathWidth, byte[] bytes, int bytesWidth)
        {
            int widest = Math.Max(pathWidth, bytesWidth);
            if (widest <= 0) return 1;
            double scale = Math.Min(1.0, 260.0 / widest);
            BitmapSource a = DecodeWidth(path, null, Math.Max(1, (int)Math.Round(pathWidth * scale)));
            BitmapSource b = DecodeWidth(null, bytes, Math.Max(1, (int)Math.Round(bytesWidth * scale)));
            if (a == null || b == null) return 1;
            BitmapSource small = a.PixelWidth * a.PixelHeight <= b.PixelWidth * b.PixelHeight ? a : b;
            BitmapSource large = ReferenceEquals(small, a) ? b : a;
            int smallStride = small.PixelWidth * 4, largeStride = large.PixelWidth * 4;
            byte[] inner = new byte[smallStride * small.PixelHeight], outer = new byte[largeStride * large.PixelHeight];
            small.CopyPixels(inner, smallStride, 0);
            large.CopyPixels(outer, largeStride, 0);
            int roomX = large.PixelWidth - small.PixelWidth, roomY = large.PixelHeight - small.PixelHeight;
            // 差得太多（超过一半）就不是"补了点白边"，直接当新图。
            if (roomX < 0 || roomY < 0 || roomX > small.PixelWidth / 2 || roomY > small.PixelHeight / 2) return 1;
            double best = 1;
            for (int offsetY = 0; offsetY <= roomY; offsetY++)
            {
                for (int offsetX = 0; offsetX <= roomX; offsetX++)
                {
                    long changed = 0;
                    for (int y = 0; y < small.PixelHeight; y++)
                    {
                        int rowInner = y * smallStride, rowOuter = (offsetY + y) * largeStride + offsetX * 4;
                        for (int x = 0; x < small.PixelWidth; x++)
                        {
                            int i = rowInner + x * 4, j = rowOuter + x * 4;
                            if (Math.Abs(inner[i] - outer[j]) + Math.Abs(inner[i + 1] - outer[j + 1]) + Math.Abs(inner[i + 2] - outer[j + 2]) > 32) changed++;
                        }
                    }
                    double ratio = (double)changed / (small.PixelWidth * small.PixelHeight);
                    if (ratio < best) best = ratio;
                    if (best == 0) return 0;
                }
            }
            return best;
        }

        static BitmapSource DecodeWidth(string path, byte[] bytes, int width)
        {
            try
            {
                using (Stream stream = path != null
                    ? (Stream)new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)
                    : new MemoryStream(bytes, false))
                {
                    BitmapFrame frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                    int natural = frame.PixelWidth;
                    stream.Position = 0;
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.DecodePixelWidth = Math.Max(1, Math.Min(width, natural));
                    image.EndInit();
                    image.Freeze();
                    return new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
                }
            }
            catch (IOException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (ArgumentException) { return null; }
        }
    }

    internal enum CaptureSource { Folder, Clipboard }

    internal sealed class CaptureReceipts
    {
        sealed class Receipt
        {
            public string Hash;
            public CaptureSource Source;
            public DateTime Time;
            public bool Paired;
        }

        readonly List<Receipt> recent = new List<Receipt>();

        public bool Accept(string hash, CaptureSource source, DateTime time)
        {
            return Accept(hash, source, time, TimeSpan.Zero);
        }

        // repeat：同一来源在窗口内再次到达相同内容时视为重复。
        // 截图工具在一次截图或标注过程中会反复重写剪贴板，用它吸收这些重写，避免同一次操作留下多张副本。
        public bool Accept(string hash, CaptureSource source, DateTime time, TimeSpan repeat)
        {
            recent.RemoveAll(r => time - r.Time > TimeSpan.FromSeconds(5));
            if (repeat > TimeSpan.Zero && recent.Any(r => r.Hash == hash && r.Source == source && time - r.Time <= repeat)) return false;
            // 只合并文件夹与剪贴板对同一次截图的通知；连续截取相同内容仍可保留。
            var pair = recent.FirstOrDefault(r => !r.Paired && r.Hash == hash && r.Source != source);
            if (pair != null) { pair.Paired = true; return false; }
            recent.Add(new Receipt { Hash = hash, Source = source, Time = time });
            return true;
        }
    }

    internal sealed class CaptureItem
    {
        public readonly string Path;
        public ImageContent Image;
        public DateTime Written;

        public CaptureItem(string path, ImageContent image)
        {
            Path = System.IO.Path.GetFullPath(path);
            Image = image.ForFile(Path);
            Written = File.GetLastWriteTimeUtc(Path);
        }
    }

    internal sealed class Gallery
    {
        public readonly List<CaptureItem> Items = new List<CaptureItem>();
        public readonly List<CaptureItem> Collected = new List<CaptureItem>();
        public readonly StateStore Store;
        public event Action Changed;
        public event Action<CaptureItem, CaptureItem> ImageReplaced;

        public Gallery(StateStore store) { Store = store; }

        public bool Contains(string path) { return Items.Any(i => FileRules.SameFile(i.Path, path)); }

        public CaptureItem Collect(string path, ImageContent image)
        {
            var item = Collected.FirstOrDefault(i => FileRules.SameFile(i.Path, path));
            if (item != null) return item;
            item = new CaptureItem(path, image);
            Collected.Add(item);
            Save();
            Notify();
            return item;
        }

        public void Add(string path, ImageContent image)
        {
            if (Contains(path)) return;
            var prevItems = Items.ToArray();
            var prevCollected = Collected.ToArray();
            var item = Collected.FirstOrDefault(i => FileRules.SameFile(i.Path, path));
            if (item == null) { item = new CaptureItem(path, image); Collected.Add(item); }
            else if (item.Image != image) { item.Image = image.ForFile(path); item.Written = File.GetLastWriteTimeUtc(path); }
            Items.Add(item);
            if (Items.Count > 50) Items.RemoveAt(0);
            try { Save(); }
            catch
            {
                Items.Clear(); Items.AddRange(prevItems);
                Collected.Clear(); Collected.AddRange(prevCollected);
                Store.State.Images = Items.Select(i => i.Path).ToList();
                Store.State.Collection = Collected.Select(i => i.Path).ToList();
                throw;
            }
            Notify();
        }

        public void Remove(CaptureItem item)
        {
            int index = Items.IndexOf(item);
            if (index < 0) return;
            Items.Remove(item);
            try { Save(); } catch { Items.Insert(index, item); Store.State.Images = Items.Select(i => i.Path).ToList(); throw; }
            Notify();
        }

        public void RemoveMany(IEnumerable<CaptureItem> items)
        {
            var removed = new HashSet<CaptureItem>(items);
            var previous = Items.ToArray();
            if (Items.RemoveAll(item => removed.Contains(item)) == 0) return;
            try { Save(); }
            catch { Items.Clear(); Items.AddRange(previous); Store.State.Images = Items.Select(i => i.Path).ToList(); throw; }
            Notify();
        }

        public void Clear()
        {
            var before = Items.ToArray();
            Items.Clear();
            try { Save(); } catch { Items.AddRange(before); Store.State.Images = Items.Select(i => i.Path).ToList(); throw; }
            Notify();
        }

        public void Forget(CaptureItem item)
        {
            int hanging = Items.IndexOf(item), collected = Collected.IndexOf(item);
            Items.Remove(item);
            Collected.Remove(item);
            try { Save(); }
            catch
            {
                if (hanging >= 0) Items.Insert(hanging, item);
                if (collected >= 0) Collected.Insert(collected, item);
                Store.State.Images = Items.Select(i => i.Path).ToList();
                Store.State.Collection = Collected.Select(i => i.Path).ToList();
                throw;
            }
            Notify();
        }

        public CaptureItem Replace(CaptureItem item, string path)
        {
            return ReplaceImage(item, path, item.Image);
        }

        // 用新图片顶替同一条记录，位置保持不变：截图工具标注过程中的中间版本不应该在绳子上留下一串副本。
        public CaptureItem ReplaceImage(CaptureItem item, string path, ImageContent image)
        {
            int hanging = Items.IndexOf(item), collected = Collected.IndexOf(item);
            if (collected < 0) return null;
            var copy = new CaptureItem(path, image);
            if (hanging >= 0) Items[hanging] = copy;
            Collected[collected] = copy;
            var offsets = new Dictionary<string, double>(Store.State.CardOffsets);
            double offset; if (Store.State.CardOffsets.TryGetValue(item.Path, out offset)) { Store.State.CardOffsets.Remove(item.Path); Store.State.CardOffsets[path] = offset; }
            try { Save(); }
            catch
            {
                Store.State.CardOffsets = offsets;
                if (hanging >= 0) Items[hanging] = item;
                Collected[collected] = item;
                Store.State.Images = Items.Select(i => i.Path).ToList();
                Store.State.Collection = Collected.Select(i => i.Path).ToList();
                throw;
            }
            if (ImageReplaced != null) ImageReplaced(item, copy);
            Notify();
            return copy;
        }

        public void Prune()
        {
            int removed = Items.RemoveAll(i => !File.Exists(i.Path));
            removed += Collected.RemoveAll(i => !File.Exists(i.Path));
            if (removed == 0) return;
            Save();
            Notify();
        }

        // 清理「几天前」的旧图：超过这个时间的记录全部移出清单，
        // 收集文件夹内的副本同时送进回收站（还能找回），手动添加的图片只移除记录、不改动原文件。
        // 返回实际清理的张数。
        public int PurgeOlderThan(int days)
        {
            if (days <= 0) return 0;
            DateTime deadline = DateTime.UtcNow.AddDays(-days);
            var stale = Collected.Where(item => Stamp(item) < deadline).ToArray();
            if (stale.Length == 0) return 0;
            var removed = new HashSet<CaptureItem>();
            foreach (var item in stale)
            {
                if (!FileRules.IsInside(item.Path, Store.Inbox)) { removed.Add(item); continue; }
                try
                {
                    FileRules.AssertPlainTree(item.Path, Store.Root);
                    if (File.Exists(item.Path)) FileSystem.DeleteFile(item.Path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.DoNothing);
                    if (!File.Exists(item.Path)) removed.Add(item);
                }
                catch (Exception error) { Store.Log(error); }
            }
            Items.RemoveAll(item => removed.Contains(item));
            Collected.RemoveAll(item => removed.Contains(item));
            Save();
            Notify();
            return removed.Count;
        }

        // 判断「新旧」优先看文件当前的修改时间：截图被标注、被替换过之后记录里的旧时间不再准确。
        static DateTime Stamp(CaptureItem item)
        {
            try { return File.Exists(item.Path) ? File.GetLastWriteTimeUtc(item.Path) : item.Written; }
            catch { return item.Written; }
        }

        public void Notify() { if (Changed != null) Changed(); }

        void Save()
        {
            Store.State.Images = Items.Select(i => i.Path).ToList();
            Store.State.Collection = Collected.Select(i => i.Path).ToList();
            Store.Save();
        }
    }
}
