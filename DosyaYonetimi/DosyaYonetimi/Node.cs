using System;
using System.Collections.Generic;
using System.Text;

namespace DosyaYonetimi
{
   
    public class Node
    {
        private readonly List<Node> children = new();

        public string Name { get; internal set; }
        public bool IsFolder { get; }
        public Node? Parent { get; private set; }

        /// <summary>Çocuklar her zaman sıralı tutulur: önce klasörler, sonra dosyalar, her grup alfabetik.</summary>
        public IReadOnlyList<Node> Children => children;

        public DateTime CreatedAt { get; internal set; }
        public DateTime ModifiedAt { get; internal set; }

        // Yalnızca dosyalar için anlamlıdır.
        public string Content { get; private set; } = "";
        public long FileSize { get; private set; }

        public Node(string name, bool isFolder)
        {
            Name = name;
            IsFolder = isFolder;
            CreatedAt = DateTime.Now;
            ModifiedAt = CreatedAt;
        }

        public bool IsRoot => Parent == null;
        public bool IsLeaf => children.Count == 0;

        /// <summary>Kökten bu düğüme kadar olan kenar sayısı. O(derinlik).</summary>
        public int Depth
        {
            get
            {
                int depth = 0;
                for (Node? n = Parent; n != null; n = n.Parent) depth++;
                return depth;
            }
        }

        /// <summary>Kökten bu düğüme kadar olan tam yol (ör. /Belgeler/Okul). Özyinelemeli.</summary>
        public string FullPath
        {
            get
            {
                if (Parent == null) return "/";
                if (Parent.Parent == null) return "/" + Name;
                return Parent.FullPath + "/" + Name;
            }
        }

        /// <summary>Doğrudan çocuklar arasında isimle arama. O(k), k = çocuk sayısı.</summary>
        public Node? FindChild(string name)
        {
            foreach (var child in children)
                if (child.Name == name) return child;
            return null;
        }

        /// <summary>Çocuğu sıralı konuma ekler ve ebeveyn bağlantısını kurar.</summary>
        public void AddChild(Node child)
        {
            if (!IsFolder) throw new InvalidOperationException("Dosyanın alt öğesi olamaz.");
            if (child.Parent != null) throw new InvalidOperationException("Düğümün zaten bir ebeveyni var.");

            int index = 0;
            while (index < children.Count && Compare(children[index], child) <= 0) index++;
            children.Insert(index, child);

            child.Parent = this;
            ModifiedAt = DateTime.Now;
        }

        /// <summary>Çocuğu listeden çıkarır ve ebeveyn bağlantısını koparır.</summary>
        public void RemoveChild(Node child)
        {
            if (children.Remove(child))
            {
                child.Parent = null;
                ModifiedAt = DateTime.Now;
            }
        }

        /// <summary>Bu düğüm, verilen düğümün üst klasörlerinden biri mi? Yukarı doğru yürür: O(derinlik).</summary>
        public bool IsAncestorOf(Node other)
        {
            for (Node? n = other.Parent; n != null; n = n.Parent)
                if (n == this) return true;
            return false;
        }

        public void WriteContent(string text)
        {
            if (IsFolder) throw new InvalidOperationException("Klasöre içerik yazılamaz.");
            Content = text;
            FileSize = Encoding.UTF8.GetByteCount(text);
            ModifiedAt = DateTime.Now;
        }

        /// <summary>İçeriği yüklenmeyen dosyalar için (import) sadece boyutu ayarlar.</summary>
        internal void SetContentAndSize(string content, long size)
        {
            Content = content;
            FileSize = size;
        }

        /// <summary>Düğümün ve tüm alt ağacının bağımsız bir kopyasını üretir (özyinelemeli, pre-order).</summary>
        public Node DeepCopy(string newName)
        {
            var copy = new Node(newName, IsFolder);
            copy.SetContentAndSize(Content, FileSize);
            foreach (var child in children)
                copy.AddChild(child.DeepCopy(child.Name));
            return copy;
        }

        private static int Compare(Node a, Node b)
        {
            if (a.IsFolder != b.IsFolder) return a.IsFolder ? -1 : 1;
            int result = string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            return result != 0 ? result : string.CompareOrdinal(a.Name, b.Name);
        }

        public override string ToString() => FullPath;
    }
}
