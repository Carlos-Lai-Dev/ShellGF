using System;
using System.Globalization;

namespace ShellGF.Runtime.Configuration
{
    /// <summary>每种返回类型只创建一次解析委托，常用类型直接解析，不经过 object 数值装箱。</summary>
    internal static class ConfigValueParser<T>
    {
        internal static readonly Func<string, T> Parse = CreateParser();

        private static Func<string, T> CreateParser()
        {
            Type type = typeof(T);
            Delegate parser;
            if (type == typeof(string))
                parser = new Func<string, string>(text => text);
            else if (type == typeof(bool))
                parser = new Func<string, bool>(bool.Parse);
            else if (type == typeof(int))
                parser = new Func<string, int>(text => int.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(float))
                parser = new Func<string, float>(text => float.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(double))
                parser = new Func<string, double>(text => double.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(decimal))
                parser = new Func<string, decimal>(text => decimal.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(long))
                parser = new Func<string, long>(text => long.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(uint))
                parser = new Func<string, uint>(text => uint.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(ulong))
                parser = new Func<string, ulong>(text => ulong.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(short))
                parser = new Func<string, short>(text => short.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(ushort))
                parser = new Func<string, ushort>(text => ushort.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(byte))
                parser = new Func<string, byte>(text => byte.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(sbyte))
                parser = new Func<string, sbyte>(text => sbyte.Parse(text, CultureInfo.InvariantCulture));
            else if (type == typeof(char))
                parser = new Func<string, char>(char.Parse);
            else if (type == typeof(DateTime))
                parser = new Func<string, DateTime>(text => DateTime.Parse(text, CultureInfo.InvariantCulture));
            else
                return text => (T)Convert.ChangeType(text, type, CultureInfo.InvariantCulture);

            // T 已与解析结果类型精确匹配；这里仅转换委托引用，不转换或装箱解析后的值。
            return (Func<string, T>)parser;
        }
    }
}
