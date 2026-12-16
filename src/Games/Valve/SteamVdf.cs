using System;
using System.Collections.Generic;
using System.IO;

namespace GamePresence
{
    // Keep offsets in the original KeyValues text. Editing a single setting must
    // preserve the other keys, escape sequences, whitespace, comments and BOM.
    internal sealed class SteamVdf
    {
        internal string Name;
        internal string Value;
        internal int End;
        internal List<SteamVdf> Children;

        internal static SteamVdf Parse(string text)
        {
            int offset = 0;
            return ReadGroup(text, ref offset, 0);
        }

        internal SteamVdf Child(string name)
        {
            if (Children == null) throw new InvalidDataException();
            SteamVdf found = null;
            foreach (var child in Children)
            {
                if (!string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
                if (found != null) throw new InvalidDataException();
                found = child;
            }
            return found;
        }

        internal SteamVdf Group(string name)
        {
            var node = Child(name);
            if (node == null || node.Children == null) throw new InvalidDataException();
            return node;
        }

        private static SteamVdf ReadGroup(string text, ref int offset, int depth)
        {
            if (depth > 64) throw new InvalidDataException();
            var group = new SteamVdf { Children = new List<SteamVdf>() };
            while (true)
            {
                SkipSpace(text, ref offset);
                if (offset == text.Length || text[offset] == '}')
                {
                    if ((offset == text.Length) != (depth == 0)) throw new InvalidDataException();
                    group.End = offset;
                    if (depth > 0) offset++;
                    return group;
                }
                string name = ReadString(text, ref offset);
                SkipSpace(text, ref offset);
                if (offset == text.Length) throw new InvalidDataException();
                SteamVdf node;
                if (text[offset] == '{')
                {
                    offset++;
                    node = ReadGroup(text, ref offset, depth + 1);
                }
                else
                {
                    string value = ReadString(text, ref offset);
                    node = new SteamVdf { Value = value, End = offset - 1 };
                }
                node.Name = name;
                group.Children.Add(node);
            }
        }

        private static void SkipSpace(string text, ref int offset)
        {
            while (offset < text.Length)
            {
                if (char.IsWhiteSpace(text[offset]) || (offset == 0 && text[offset] == '\uFEFF'))
                    offset++;
                else if (text[offset] == '/' && offset + 1 < text.Length && text[offset + 1] == '/')
                {
                    while (offset < text.Length && text[offset] != '\n') offset++;
                }
                else return;
            }
        }

        private static string ReadString(string text, ref int offset)
        {
            if (offset == text.Length || text[offset++] != '"') throw new InvalidDataException();
            int start = offset;
            while (offset < text.Length)
            {
                char c = text[offset++];
                if (c == '"') return text.Substring(start, offset - start - 1);
                if (c == '\\') offset++;
            }
            throw new InvalidDataException();
        }
    }
}
