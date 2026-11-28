// Ported from Kneeboard Generator (same author), mission-file Lua table reader.
using System.Globalization;
using System.Text;

namespace Nebo.Client.Core.Event;

/// <summary>A Lua table as DCS writes it in mission files: keys are strings or integers, values
/// are numbers, strings, booleans or nested tables.</summary>
public sealed class LuaTable
{
    public Dictionary<object, object?> Items { get; } = new();

    public object? this[object key] => Items.TryGetValue(key is int i ? (long)i : key, out var v) ? v : null;

    public LuaTable? Tab(object key) => this[key] as LuaTable;
    public string? Str(object key) => this[key] switch { string s => s, double d => d.ToString(CultureInfo.InvariantCulture), long l => l.ToString(CultureInfo.InvariantCulture), _ => null };
    public double? Num(object key) => this[key] switch { double d => d, long l => l, string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) => v, _ => null };
    public bool? Bool(object key) => this[key] as bool?;

    /// <summary>Values under integer keys 1..n, in key order.</summary>
    public IEnumerable<object?> Array() =>
        Items.Where(kv => kv.Key is long).OrderBy(kv => (long)kv.Key).Select(kv => kv.Value);

    public IEnumerable<LuaTable> Tables() => Array().OfType<LuaTable>();

    /// <summary>Parses "name = { ... }" (the mission/dictionary files) or a bare table.</summary>
    public static LuaTable ParseAssignment(string src)
    {
        var p = new Parser(src);
        p.SkipToTable();
        return p.ReadTable();
    }

    private sealed class Parser(string s)
    {
        private int _i;

        public void SkipToTable()
        {
            var eq = s.IndexOf('=');
            var brace = s.IndexOf('{');
            _i = eq >= 0 && eq < brace ? eq + 1 : Math.Max(brace, 0);
        }

        private void Ws()
        {
            while (_i < s.Length)
            {
                var c = s[_i];
                if (char.IsWhiteSpace(c)) { _i++; continue; }
                if (c == '-' && _i + 1 < s.Length && s[_i + 1] == '-')
                {
                    if (_i + 3 < s.Length && s[_i + 2] == '[' && s[_i + 3] == '[')
                    {
                        var end = s.IndexOf("]]", _i + 4, StringComparison.Ordinal);
                        _i = end < 0 ? s.Length : end + 2;
                    }
                    else
                    {
                        while (_i < s.Length && s[_i] != '\n') _i++;
                    }
                    continue;
                }
                break;
            }
        }

        public LuaTable ReadTable()
        {
            Ws();
            Expect('{');
            var t = new LuaTable();
            long n = 1;
            while (true)
            {
                Ws();
                if (Peek() == '}') { _i++; break; }
                object key;
                if (Peek() == '[' && PeekAt(1) != '[')
                {
                    _i++;
                    var k = ReadValue();
                    Ws(); Expect(']'); Ws(); Expect('=');
                    key = k is double d && d == Math.Floor(d) ? (long)d : k ?? "";
                    t.Items[key] = ReadValue();
                }
                else if (IsIdentStart(Peek()) && IsAssignmentAhead())
                {
                    var id = ReadIdent();
                    Ws(); Expect('=');
                    t.Items[id] = ReadValue();
                }
                else
                {
                    t.Items[n++] = ReadValue();
                }
                Ws();
                if (Peek() is ',' or ';') _i++;
            }
            return t;
        }

        private bool IsAssignmentAhead()
        {
            var j = _i;
            while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
            while (j < s.Length && char.IsWhiteSpace(s[j])) j++;
            return j < s.Length && s[j] == '=' && (j + 1 >= s.Length || s[j + 1] != '=');
        }

        private object? ReadValue()
        {
            Ws();
            var c = Peek();
            if (c == '{') return ReadTable();
            if (c is '"' or '\'') return ReadString(c);
            if (c == '[' && PeekAt(1) == '[')
            {
                var end = s.IndexOf("]]", _i + 2, StringComparison.Ordinal);
                var v = s[(_i + 2)..end];
                _i = end + 2;
                return v;
            }
            if (c == '-' || c == '+' || c == '.' || char.IsDigit(c)) return ReadNumber();
            var id = ReadIdent();
            return id switch { "true" => true, "false" => false, "nil" => null, _ => id };
        }

        private string ReadString(char q)
        {
            _i++;
            var sb = new StringBuilder();
            while (_i < s.Length && s[_i] != q)
            {
                var c = s[_i++];
                if (c != '\\') { sb.Append(c); continue; }
                var e = s[_i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case '\n': sb.Append('\n'); break;
                    default:
                        if (char.IsDigit(e))
                        {
                            var j = _i - 1; var k = j;
                            while (k < s.Length && k - j < 3 && char.IsDigit(s[k])) k++;
                            sb.Append((char)int.Parse(s[j..k], CultureInfo.InvariantCulture));
                            _i = k;
                        }
                        else sb.Append(e);
                        break;
                }
            }
            _i++;
            return sb.ToString();
        }

        private double ReadNumber()
        {
            var j = _i;
            while (_i < s.Length && (char.IsDigit(s[_i]) || s[_i] is '.' or '-' or '+' or 'e' or 'E' or 'x' or 'X'
                   || (s[_i] is >= 'a' and <= 'f') || (s[_i] is >= 'A' and <= 'F'))) _i++;
            var txt = s[j.._i];
            if (txt.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return long.Parse(txt[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return double.Parse(txt, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private string ReadIdent()
        {
            var j = _i;
            while (_i < s.Length && (char.IsLetterOrDigit(s[_i]) || s[_i] == '_')) _i++;
            if (j == _i) throw new FormatException($"Unexpected '{Peek()}' at {_i}");
            return s[j.._i];
        }

        private static bool IsIdentStart(char c) => char.IsLetter(c) || c == '_';
        private char Peek() => _i < s.Length ? s[_i] : '\0';
        private char PeekAt(int o) => _i + o < s.Length ? s[_i + o] : '\0';

        private void Expect(char c)
        {
            if (Peek() != c) throw new FormatException($"Expected '{c}' at {_i}, found '{Peek()}'");
            _i++;
        }
    }
}
