using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>增删显式编号的枚举成员，保留其余成员的编号与源码。</summary>
    internal static class EnumSourceWriter
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(
            ("abstract as base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '));

        internal static string Append(string source, Type enumType, string memberName, out int value)
        {
            CheckName(memberName);
            if (Enum.IsDefined(enumType, memberName)) throw new ArgumentException("该枚举名称已经存在。", nameof(memberName));
            var members = ReadMembers(source, enumType, out int start, out int end);
            string body = source.Substring(start, end - start);
            value = checked(Enum.GetValues(enumType).Cast<object>().Max(Convert.ToInt32) + 1);
            var last = members.Last();
            if (!last.Groups["comma"].Success)
                body = body.Insert(last.Groups["value"].Index + last.Groups["value"].Length, ",");
            string newline = source.Contains("\r\n") ? "\r\n" : "\n";
            string memberIndent = Regex.Match(last.Value, @"^[ \t]*").Value;
            int closeLine = source.LastIndexOf('\n', end) + 1;
            string closeIndent = source.Substring(closeLine, end - closeLine);
            if (closeIndent.Any(c => c != ' ' && c != '\t')) throw new InvalidOperationException("枚举结束括号需要独立一行。");
            return source.Substring(0, start) + body.TrimEnd() + newline + memberIndent + memberName + " = " + value + "," + newline + closeIndent + source.Substring(end);
        }

        internal static void CheckName(string memberName)
        {
            if (!Regex.IsMatch(memberName ?? string.Empty, @"^[A-Za-z_][A-Za-z0-9_]*$") || Keywords.Contains(memberName))
                throw new ArgumentException("名称需为有效英文 C# 标识符，不能是关键字。", nameof(memberName));
        }

        internal static string Remove(string source, Type enumType, string memberName)
        {
            if (!Enum.IsDefined(enumType, memberName)) throw new ArgumentException("该枚举成员不存在。", nameof(memberName));
            if (Convert.ToInt32(Enum.Parse(enumType, memberName)) == 0)
                throw new InvalidOperationException("保留 None = 0，不能删除空标识。");
            var members = ReadMembers(source, enumType, out int start, out _);
            var member = members.Single(m => m.Groups["name"].Value == memberName);
            int index = start + member.Index;
            int length = member.Length;
            if (index + length < source.Length && source[index + length] == '\n') length++;
            return source.Remove(index, length);
        }

        private static Match[] ReadMembers(string source, Type enumType, out int start, out int end)
        {
            var declaration = Regex.Match(source, @"\benum\s+" + Regex.Escape(enumType.Name) + @"\s*\{");
            if (!declaration.Success) throw new InvalidOperationException("未找到目标枚举声明。");
            start = declaration.Index + declaration.Length;
            end = source.IndexOf('}', start);
            if (end < 0) throw new InvalidOperationException("枚举声明不完整。");
            var body = source.Substring(start, end - start);
            var members = Regex.Matches(body, @"(?m)^[ \t]*(?<name>[A-Za-z_][A-Za-z0-9_]*)[ \t]*=[ \t]*(?<value>[0-9]+)(?<comma>[ \t]*,)?[ \t]*(?://[^\r\n]*)?\r?$").Cast<Match>().ToArray();
            var names = Enum.GetNames(enumType);
            if (members.Length != names.Length || members.Any(m => !names.Contains(m.Groups["name"].Value) ||
                Convert.ToInt32(Enum.Parse(enumType, m.Groups["name"].Value)) != int.Parse(m.Groups["value"].Value)))
                throw new InvalidOperationException("源码与已导入的枚举不同，请等待 Unity 导入完成。仅支持明确的十进制编号。");
            return members;
        }
    }
}
