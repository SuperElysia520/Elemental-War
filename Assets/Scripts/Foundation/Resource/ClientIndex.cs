using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FPS.Resource
{
    /// <summary>资源替换表只映射已知的客户端表现入口。扩展文件以独立地址收集，不改变固定接口。</summary>
    [Serializable]
    public sealed class ClientIndex
    {
        public const string Path = PanelCatalog.UI + "ClientIndex.json";
        private const string Prefix = "Assets/Resource/Extensions/";
        [Serializable] public sealed class Item
        {
            public string slot;
            public string path;
        }

        public int schema;
        public Item[] items;
        private readonly Dictionary<string, string> _paths = new Dictionary<string, string>(StringComparer.Ordinal);
        public string Resolve(string slot) => _paths.TryGetValue(slot, out string path) ? path : slot;

        public static ClientIndex Parse(string text)
        {
            var index = new ClientIndex();
            JsonUtility.FromJsonOverwrite(text, index);
            if (index.schema != 1 || index.items == null) throw new InvalidDataException("扩展资源目录版本不符");
            var slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in PanelCatalog.Entries())
                if (entry.Kind == ContentKind.Sprite || entry.Kind == ContentKind.Texture || entry.Kind == ContentKind.Audio ||
                    entry.Kind == ContentKind.Page || entry.Kind == ContentKind.Hud)
                    slots.Add(entry.Path);
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in index.items)
            {
                if (row == null || !slots.Contains(row.slot) || index._paths.ContainsKey(row.slot) ||
                    string.IsNullOrWhiteSpace(row.path) || !row.path.StartsWith(Prefix, StringComparison.Ordinal) ||
                    row.path.Contains("..") || row.path.Contains("\\") || !paths.Add(row.path))
                    throw new InvalidDataException("扩展目录包含无效入口或重复资源");
                index._paths.Add(row.slot, row.path);
            }
            return index;
        }
    }
}
