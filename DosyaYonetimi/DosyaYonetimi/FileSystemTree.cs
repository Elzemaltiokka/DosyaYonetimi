using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DosyaYonetimi
{
    /// <summary>Kullanıcıya gösterilecek, beklenen hatalar (geçersiz isim, bulunamadı vb.).</summary>
    public class FsException : Exception
    {
        public FsException(string message) : base(message) { }
    }

    public record TreeStats(int Folders, int Files, int Leaves, long TotalSize, int Height, int MaxDegree, Node? WidestFolder);

    public class ImportResult
    {
        public int Folders;
        public int Files;
        public int Skipped;
        public bool LimitReached;
        public Node? Imported;
    }


    public class FileSystemTree
    {
        private static readonly char[] InvalidNameChars = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };
        public const int MaxNameLength = 255;

        public Node Root { get; private set; }
        public Node Current { get; private set; }

        public FileSystemTree()
        {
            Root = new Node("/", true);
            Current = Root;
        }

        public static bool IsValidName(string name, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(name)) error = "İsim boş olamaz.";
            else if (name == "." || name == "..") error = "'.' ve '..' isim olarak kullanılamaz.";
            else if (name.IndexOfAny(InvalidNameChars) >= 0) error = "İsim şu karakterleri içeremez: / \\ : * ? \" < > |";
            else if (name != name.Trim()) error = "İsim boşlukla başlayamaz veya bitemez.";
            else if (name.Length > MaxNameLength) error = $"İsim en fazla {MaxNameLength} karakter olabilir.";
            return error == "";
        }

        public static void ValidateName(string name)
        {
            if (!IsValidName(name, out string error))
                throw new FsException($"Geçersiz isim '{name}': {error}");
        }

        public Node? Resolve(string path)
        {
            Node node = path.StartsWith("/") ? Root : Current;

            foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!node.IsFolder) return null;           // dosyanın "içine" girilemez
                if (part == ".") continue;
                if (part == "..") { node = node.Parent ?? Root; continue; }

                Node? child = node.FindChild(part);
                if (child == null) return null;
                node = child;
            }
            return node;
        }

        public Node Get(string path) =>
            Resolve(path) ?? throw new FsException($"'{path}' bulunamadı.");

        public Node GetFolder(string path)
        {
            Node node = Get(path);
            if (!node.IsFolder) throw new FsException($"'{path}' bir klasör değil.");
            return node;
        }

        public Node GetFile(string path)
        {
            Node node = Get(path);
            if (node.IsFolder) throw new FsException($"'{path}' bir dosya değil, klasör.");
            return node;
        }

        /// <summary>"a/b/c" yolunu (a/b klasörü, "c" ismi) olarak ayırır; üst klasör var olmalıdır.</summary>
        private (Node parent, string name) SplitPath(string path)
        {
            var (parentPath, name) = SplitPathText(path);
            return (GetFolder(parentPath), name);
        }

        /// <summary>Yalnızca metni böler: "a/b/c" → ("a/b", "c"), "c" → (".", "c"), "/c" → ("/", "c").</summary>
        private static (string parentPath, string name) SplitPathText(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new FsException("Yol veya isim boş olamaz.");
            string trimmed = path.TrimEnd('/');
            if (trimmed.Length == 0) throw new FsException("Bu işlem için kök klasör kullanılamaz.");

            int slash = trimmed.LastIndexOf('/');
            string parentPath = slash < 0 ? "." : (slash == 0 ? "/" : trimmed.Substring(0, slash));
            return (parentPath, trimmed.Substring(slash + 1));
        }

        // ------------------------------------------------------------------
        // Oluşturma ve gezinme
        // ------------------------------------------------------------------

        private static Node AddNew(Node parent, string name, bool isFolder)
        {
            ValidateName(name);
            if (parent.FindChild(name) != null)
                throw new FsException($"'{parent.FullPath}' içinde '{name}' adında bir öğe zaten var.");

            var node = new Node(name, isFolder);
            parent.AddChild(node);
            return node;
        }

        /// <summary>Klasör oluşturur. createParents = true ise yoldaki eksik klasörleri de oluşturur (mkdir -p).</summary>
        public Node CreateFolder(string path, bool createParents = false)
        {
            if (!createParents)
            {
                var (parentPath, name) = SplitPathText(path);
                if (Resolve(parentPath) == null)
                    throw new FsException($"'{parentPath}' bulunamadı. Ara klasörleri de oluşturmak için: mkdir -p {path}");
                return AddNew(GetFolder(parentPath), name, true);
            }

            if (string.IsNullOrWhiteSpace(path)) throw new FsException("Yol veya isim boş olamaz.");
            Node node = path.StartsWith("/") ? Root : Current;
            foreach (string part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == ".") continue;
                if (part == "..") { node = node.Parent ?? Root; continue; }

                Node? child = node.FindChild(part);
                if (child == null) child = AddNew(node, part, true);
                else if (!child.IsFolder) throw new FsException($"'{child.FullPath}' bir dosya; içinde klasör oluşturulamaz.");
                node = child;
            }
            return node;
        }

        public Node CreateFile(string path)
        {
            var (parent, name) = SplitPath(path);
            return AddNew(parent, name, false);
        }

        public void ChangeDirectory(string path) => Current = GetFolder(path);

        // ------------------------------------------------------------------
        // Düzenleme
        // ------------------------------------------------------------------

        /// <summary>Silme kurallarını kontrol eder. Program, onay sormadan önce bunu çağırır.</summary>
        public void EnsureRemovable(Node target)
        {
            if (target.IsRoot) throw new FsException("Kök klasör silinemez.");
            if (target == Current || target.IsAncestorOf(Current))
                throw new FsException("Şu an içinde bulunduğunuz klasör (veya onun bir üst klasörü) silinemez. Önce başka bir klasöre geçin.");
        }

        public void Remove(Node target)
        {
            EnsureRemovable(target);
            target.Parent!.RemoveChild(target);   // alt ağacın tamamı bu tek bağla birlikte ağaçtan ayrılır
        }

        public void Rename(string path, string newName)
        {
            Node target = Get(path);
            if (target.IsRoot) throw new FsException("Kök klasörün adı değiştirilemez.");
            ValidateName(newName);
            if (target.Name == newName) return;

            Node parent = target.Parent!;
            if (parent.FindChild(newName) != null)
                throw new FsException($"'{parent.FullPath}' içinde '{newName}' adında bir öğe zaten var.");

            // Sıralı listede doğru yere yerleşsin diye çıkarıp yeniden ekliyoruz.
            parent.RemoveChild(target);
            target.Name = newName;
            parent.AddChild(target);
        }
        private (Node parent, string name) ResolveDestination(Node source, string destPath)
        {
            Node? dest = Resolve(destPath);
            if (dest != null)
            {
                if (dest == source) throw new FsException("Kaynak ve hedef aynı.");
                if (!dest.IsFolder) throw new FsException($"Hedefte '{dest.Name}' adında bir dosya zaten var.");
                return (dest, source.Name);
            }

            var (parent, name) = SplitPath(destPath);
            ValidateName(name);
            return (parent, name);
        }

        public Node Move(string sourcePath, string destPath)
        {
            Node source = Get(sourcePath);
            if (source.IsRoot) throw new FsException("Kök klasör taşınamaz.");

            var (newParent, newName) = ResolveDestination(source, destPath);

            // Döngü kontrolü: hedef, kaynağın kendisi ya da alt ağacında olamaz.
            if (newParent == source || source.IsAncestorOf(newParent))
                throw new FsException("Bir klasör kendi içine veya kendi alt klasörlerinden birine taşınamaz.");
            if (newParent == source.Parent && newName == source.Name)
                throw new FsException("Kaynak ve hedef aynı.");
            if (newParent.FindChild(newName) != null)
                throw new FsException($"'{newParent.FullPath}' içinde '{newName}' adında bir öğe zaten var.");

            source.Parent!.RemoveChild(source);
            source.Name = newName;
            newParent.AddChild(source);
            return source;
        }

        public Node Copy(string sourcePath, string destPath)
        {
            Node source = Get(sourcePath);
            if (source.IsRoot) throw new FsException("Kök klasör kopyalanamaz.");

            var (newParent, newName) = ResolveDestination(source, destPath);

            if (newParent == source || source.IsAncestorOf(newParent))
                throw new FsException("Bir klasör kendi içine veya kendi alt klasörlerinden birine kopyalanamaz.");
            if (newParent.FindChild(newName) != null)
                throw new FsException($"'{newParent.FullPath}' içinde '{newName}' adında bir öğe zaten var.");

            Node copy = source.DeepCopy(newName);
            newParent.AddChild(copy);
            return copy;
        }

        /// <summary>Dosyaya yazar; dosya yoksa oluşturur.</summary>
        public Node WriteFile(string path, string text, bool append)
        {
            Node? node = Resolve(path);
            if (node == null) node = CreateFile(path);
            else if (node.IsFolder) throw new FsException($"'{path}' bir klasör; içine metin yazılamaz.");

            node.WriteContent(append ? node.Content + text : text);
            return node;
        }

        // ------------------------------------------------------------------
        // Ağaç üzerinde dolaşma (traversal)
        // -----------------------------------------------------------------
        public static IEnumerable<Node> PreOrder(Node start)
        {
            var stack = new Stack<Node>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                Node node = stack.Pop();
                yield return node;
                // Çocukları ters sırada iterek ilk çocuğun önce çıkmasını sağlıyoruz.
                for (int i = node.Children.Count - 1; i >= 0; i--)
                    stack.Push(node.Children[i]);
            }
        }

        
        public static IEnumerable<Node> PostOrder(Node node)
        {
            foreach (Node child in node.Children)
                foreach (Node n in PostOrder(child))
                    yield return n;
            yield return node;
        }

        /// <summary>Genişlik öncelikli (BFS) dolaşma; düğümleri seviye seviye döndürür. BFS = kuyruk (Queue).</summary>
        public static List<List<Node>> LevelOrder(Node start)
        {
            var levels = new List<List<Node>>();
            var queue = new Queue<Node>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                int levelSize = queue.Count;            // bu seviyedeki düğüm sayısı
                var level = new List<Node>(levelSize);
                for (int i = 0; i < levelSize; i++)
                {
                    Node node = queue.Dequeue();
                    level.Add(node);
                    foreach (Node child in node.Children) queue.Enqueue(child);
                }
                levels.Add(level);
            }
            return levels;
        }

      
        public List<Node> Find(string pattern, Node start)
        {
            string regexText = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            var regex = new Regex(regexText, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            var results = new List<Node>();
            foreach (Node node in PreOrder(start))
                if (!node.IsRoot && regex.IsMatch(node.Name))
                    results.Add(node);
            return results;
        }

        // ------------------------------------------------------------------
        // Hesaplamalar (özyinelemeli, post-order mantığı: önce çocuklar hesaplanır)
        // ------------------------------------------------------------------

        /// <summary>Dosyanın boyutu ya da klasördeki tüm dosyaların toplam boyutu.</summary>
        public static long GetSize(Node node)
        {
            if (!node.IsFolder) return node.FileSize;
            long total = 0;
            foreach (Node child in node.Children) total += GetSize(child);
            return total;
        }

        /// <summary>Alt ağacın yüksekliği: yaprak = 0, diğerleri = 1 + en yüksek çocuk.</summary>
        public static int Height(Node node)
        {
            int max = -1;
            foreach (Node child in node.Children) max = Math.Max(max, Height(child));
            return max + 1;
        }

        /// <summary>Alt ağaçtaki klasör ve dosya sayıları (başlangıç düğümü hariç).</summary>
        public static (int folders, int files) CountDescendants(Node start)
        {
            int folders = 0, files = 0;
            foreach (Node node in PreOrder(start))
            {
                if (node == start) continue;
                if (node.IsFolder) folders++; else files++;
            }
            return (folders, files);
        }

        public static TreeStats GetStats(Node start)
        {
            int folders = 0, files = 0, leaves = 0, maxDegree = 0;
            long totalSize = 0;
            Node? widest = null;

            foreach (Node node in PreOrder(start))
            {
                if (node.IsFolder) folders++;
                else { files++; totalSize += node.FileSize; }
                if (node.IsLeaf) leaves++;
                if (node.Children.Count > maxDegree) { maxDegree = node.Children.Count; widest = node; }
            }
            return new TreeStats(folders, files, leaves, totalSize, Height(start), maxDegree, widest);
        }

        // ------------------------------------------------------------------
        // Kaydet / Yükle (JSON). Parent referansı döngü oluşturduğu için ayrı bir DTO kullanılır.
        // ------------------------------------------------------------------

        private class NodeDto
        {
            public string Name { get; set; } = "";
            public bool IsFolder { get; set; }
            public string? Content { get; set; }
            public long Size { get; set; }
            public DateTime CreatedAt { get; set; }
            public DateTime ModifiedAt { get; set; }
            public List<NodeDto>? Children { get; set; }
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,   // elle yazılmış dosyalarda "name" de "Name" gibi okunur
            MaxDepth = 1024,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // Türkçe karakterler okunabilir kalsın
        };

        private static NodeDto ToDto(Node node) => new()
        {
            Name = node.Name,
            IsFolder = node.IsFolder,
            Content = node.IsFolder ? null : node.Content,
            Size = node.IsFolder ? 0 : node.FileSize,
            CreatedAt = node.CreatedAt,
            ModifiedAt = node.ModifiedAt,
            Children = node.IsFolder ? node.Children.Select(ToDto).ToList() : null
        };

        private static Node FromDto(NodeDto dto, bool isRoot)
        {
            string name = isRoot ? "/" : dto.Name;
            if (!isRoot) ValidateName(name);

            var node = new Node(name, dto.IsFolder);
            if (dto.IsFolder)
            {
                foreach (NodeDto childDto in dto.Children ?? new List<NodeDto>())
                {
                    Node child = FromDto(childDto, false);
                    if (node.FindChild(child.Name) != null)
                        throw new FsException($"Dosyada aynı klasörde iki kez geçen isim var: '{child.Name}'.");
                    node.AddChild(child);
                }
            }
            else
            {
                if (dto.Children != null && dto.Children.Count > 0)
                    throw new FsException($"Dosyada hata: '{name}' bir dosya ama alt öğeleri var.");
                string content = dto.Content ?? "";
                long size = content.Length > 0 ? Encoding.UTF8.GetByteCount(content) : Math.Max(0, dto.Size);
                node.SetContentAndSize(content, size);
            }

            // AddChild tarihleri güncellediği için kayıtlı tarihleri en sonda geri yüklüyoruz.
            if (dto.CreatedAt != default) node.CreatedAt = dto.CreatedAt;
            node.ModifiedAt = dto.ModifiedAt != default ? dto.ModifiedAt : node.CreatedAt;
            return node;
        }

        public void Save(string filePath)
        {
            try
            {
                string json = JsonSerializer.Serialize(ToDto(Root), JsonOptions);
                File.WriteAllText(filePath, json, new UTF8Encoding(false));
            }
            catch (JsonException)
            {
                throw new FsException("Ağaç kaydedilemedi: JSON biçimi en fazla yaklaşık 500 seviye iç içe klasörü destekler.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                throw new FsException($"Kaydedilemedi: {ex.Message}");
            }
        }

        /// <summary>JSON dosyasını okuyup doğrular ve yeni bir ağaç kökü döndürür; mevcut ağaca dokunmaz.</summary>
        public static Node ReadTreeFile(string filePath)
        {
            string json;
            try
            {
                json = File.ReadAllText(filePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is ArgumentException || ex is NotSupportedException)
            {
                throw new FsException($"Dosya okunamadı: {ex.Message}");
            }

            NodeDto? dto;
            try
            {
                dto = JsonSerializer.Deserialize<NodeDto>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new FsException($"Geçersiz JSON dosyası: {ex.Message}");
            }

            if (dto == null || !dto.IsFolder)
                throw new FsException("Dosyada geçerli bir kök klasör bulunamadı.");

            return FromDto(dto, true);
        }

        /// <summary>Ağacı, ReadTreeFile ile okunmuş yeni kökle değiştirir.</summary>
        public void ReplaceTree(Node newRoot)
        {
            if (!newRoot.IsRoot || !newRoot.IsFolder) throw new FsException("Geçersiz kök düğüm.");
            Root = newRoot;
            Current = newRoot;
        }

        // ------------------------------------------------------------------
        // Bilgisayardaki gerçek bir klasörü ağaca okuma (diske yazmaz)
        // ------------------------------------------------------------------

        public ImportResult Import(string realPath, Node targetFolder, int maxNodes = 5000)
        {
            if (!targetFolder.IsFolder) throw new FsException("Hedef bir klasör olmalı.");

            DirectoryInfo dir;
            try { dir = new DirectoryInfo(realPath); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                throw new FsException($"Geçersiz yol: {ex.Message}");
            }
            if (!dir.Exists) throw new FsException($"Bilgisayarda '{realPath}' klasörü bulunamadı.");

            string name = IsValidName(dir.Name, out _) ? dir.Name : "ice_aktarilan";
            if (targetFolder.FindChild(name) != null)
                throw new FsException($"'{targetFolder.FullPath}' içinde '{name}' adında bir öğe zaten var.");

            var result = new ImportResult();
            // Önce alt ağaç ayrı kurulur, en sonda tek seferde bağlanır.
            Node imported = ImportDirectory(dir, name, result, maxNodes);
            targetFolder.AddChild(imported);
            result.Imported = imported;
            return result;
        }

        private static Node ImportDirectory(DirectoryInfo dir, string name, ImportResult result, int maxNodes)
        {
            var node = new Node(name, true);
            result.Folders++;
            TrySetTimes(node, dir);

            List<FileSystemInfo> entries;
            try
            {
                entries = dir.EnumerateFileSystemInfos().ToList();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException ||
                                       ex is System.Security.SecurityException)
            {
                result.Skipped++;
                return node;
            }

            foreach (FileSystemInfo entry in entries)
            {
                if (result.Folders + result.Files >= maxNodes) { result.LimitReached = true; break; }

                // Kısayol/sembolik bağlantılar döngü oluşturabileceği için atlanır.
                if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    !IsValidName(entry.Name, out _) || node.FindChild(entry.Name) != null)
                {
                    result.Skipped++;
                    continue;
                }

                if (entry is DirectoryInfo subDir)
                {
                    node.AddChild(ImportDirectory(subDir, entry.Name, result, maxNodes));
                }
                else if (entry is FileInfo file)
                {
                    var fileNode = new Node(file.Name, false);
                    try { fileNode.SetContentAndSize("", file.Length); } catch (IOException) { }
                    TrySetTimes(fileNode, file);
                    node.AddChild(fileNode);
                    result.Files++;
                }
            }

            TrySetTimes(node, dir);   // AddChild değiştirme zamanını güncelledi; gerçeğini geri koy
            return node;
        }

        private static void TrySetTimes(Node node, FileSystemInfo info)
        {
            try
            {
                node.CreatedAt = info.CreationTime;
                node.ModifiedAt = info.LastWriteTime;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }
}
