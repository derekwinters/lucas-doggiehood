using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Doggiehood.Core.World;

namespace Doggiehood.Core.Art
{
    /// <summary>
    /// The 12 house colour schemes (#906), parsed from colour-schemes.json
    /// (generated in art-source/blender, copied unchanged into the house
    /// Resources folder). House and piece exports name their materials
    /// <c>DH_&lt;slot&gt;</c> or <c>DH_&lt;derived shade&gt;</c>, and the
    /// Unity view repaints exactly those from the scheme Core resolved for the
    /// house; every other material is scheme-independent and left alone.
    /// </summary>
    public sealed class HouseColourSchemes
    {
        /// <summary>Prefix every exported house material name carries.</summary>
        public const string MaterialPrefix = "DH_";

        /// <summary>The slot that names the roof's look, not a colour.</summary>
        public const string RoofStyleSlot = "roof_style";

        /// <summary>The scheme an unknown scheme id paints with: the same
        /// default a save falls back to (#779).</summary>
        public const int DefaultSchemeId = HouseBases.FirstSchemeId;

        private const int ChannelMax = 255;
        private const int HexLength = 7;

        private readonly List<HouseColourScheme> schemes;

        public IReadOnlyList<string> Slots { get; }

        public int Count => schemes.Count;

        private HouseColourSchemes(List<string> slots, List<HouseColourScheme> schemes)
        {
            Slots = slots;
            this.schemes = schemes;
        }

        /// <summary>Scheme ids are 1-based positions in the file's scheme list.</summary>
        public bool Contains(int schemeId) => schemeId >= HouseBases.FirstSchemeId && schemeId < HouseBases.FirstSchemeId + schemes.Count;

        /// <summary>The scheme with this id, or the default scheme for an
        /// unknown id. Never throws.</summary>
        public HouseColourScheme Get(int schemeId) =>
            schemes[(Contains(schemeId) ? schemeId : DefaultSchemeId) - HouseBases.FirstSchemeId];

        public static HouseColourSchemes Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var root = (Dictionary<string, object>)new JsonReader(json).ReadValue();

            var slots = new List<string>();
            foreach (var s in (List<object>)root["slots"]) slots.Add((string)s);

            var derived = new Dictionary<string, DerivedShade>();
            var derivedBlock = (Dictionary<string, object>)root["derived"];
            foreach (var pair in (Dictionary<string, object>)derivedBlock["materials"])
            {
                var rule = (Dictionary<string, object>)pair.Value;
                derived[pair.Key] = new DerivedShade((string)rule["slot"], (double)rule["factor"]);
            }

            var schemes = new List<HouseColourScheme>();
            var list = (List<object>)root["schemes"];
            for (var i = 0; i < list.Count; i++)
            {
                var values = new Dictionary<string, string>();
                var entry = (Dictionary<string, object>)list[i];
                foreach (var pair in entry) values[pair.Key] = pair.Value as string;
                schemes.Add(new HouseColourScheme(HouseBases.FirstSchemeId + i, values, slots, derived));
            }

            return new HouseColourSchemes(slots, schemes);
        }

        /// <summary>A slot colour times a factor, per channel, truncated and
        /// capped at 255: the same rule as darken() in dh_house_kit.py.</summary>
        internal static string Scale(string hex, double factor)
        {
            var c = ColorRgb.Parse(hex);
            var sb = new StringBuilder("#", HexLength);
            foreach (var channel in new[] { c.R, c.G, c.B })
            {
                var byteValue = (int)Math.Round(channel * ChannelMax);
                sb.Append(Math.Min(ChannelMax, (int)(byteValue * factor)).ToString("X2", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        internal readonly struct DerivedShade
        {
            public string Slot { get; }
            public double Factor { get; }

            public DerivedShade(string slot, double factor)
            {
                Slot = slot;
                Factor = factor;
            }
        }

        /// <summary>Just enough JSON for the generated scheme file: objects,
        /// arrays, strings, numbers (as double), true, false and null. Also
        /// reads the glTF exports' JSON for the cut-out texture scan (#1134).</summary>
        internal sealed class JsonReader
        {
            private readonly string text;
            private int pos;

            public JsonReader(string text)
            {
                this.text = text;
            }

            public object ReadValue()
            {
                SkipSpace();
                var c = text[pos];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (Literal("true")) return true;
                if (Literal("false")) return false;
                if (Literal("null")) return null;
                return ReadNumber();
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                pos++;
                SkipSpace();
                if (text[pos] == '}') { pos++; return result; }
                while (true)
                {
                    SkipSpace();
                    var key = ReadString();
                    SkipSpace();
                    Expect(':');
                    result[key] = ReadValue();
                    SkipSpace();
                    if (text[pos] == ',') { pos++; continue; }
                    Expect('}');
                    return result;
                }
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                pos++;
                SkipSpace();
                if (text[pos] == ']') { pos++; return result; }
                while (true)
                {
                    result.Add(ReadValue());
                    SkipSpace();
                    if (text[pos] == ',') { pos++; continue; }
                    Expect(']');
                    return result;
                }
            }

            private string ReadString()
            {
                Expect('"');
                var sb = new StringBuilder();
                while (text[pos] != '"')
                {
                    var c = text[pos++];
                    if (c != '\\') { sb.Append(c); continue; }
                    var e = text[pos++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            sb.Append((char)int.Parse(text.Substring(pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            pos += 4;
                            break;
                        default: sb.Append(e); break;
                    }
                }

                pos++;
                return sb.ToString();
            }

            private double ReadNumber()
            {
                var start = pos;
                while (pos < text.Length && "+-0123456789.eE".IndexOf(text[pos]) >= 0) pos++;
                if (pos == start) throw new FormatException("Unexpected character in colour-schemes JSON at " + start);
                return double.Parse(text.Substring(start, pos - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }

            private bool Literal(string word)
            {
                if (string.CompareOrdinal(text, pos, word, 0, word.Length) != 0) return false;
                pos += word.Length;
                return true;
            }

            private void Expect(char c)
            {
                if (text[pos] != c) throw new FormatException("Expected '" + c + "' in colour-schemes JSON at " + pos);
                pos++;
            }

            private void SkipSpace()
            {
                while (pos < text.Length && char.IsWhiteSpace(text[pos])) pos++;
            }
        }
    }

    /// <summary>One colour scheme: its slot values and the material colours
    /// they paint.</summary>
    public sealed class HouseColourScheme
    {
        private const string NameKey = "name";

        private readonly Dictionary<string, string> values;
        private readonly HashSet<string> colourSlots;
        private readonly Dictionary<string, HouseColourSchemes.DerivedShade> derived;

        public int Id { get; }

        public string Name { get; }

        public string RoofStyle { get; }

        internal HouseColourScheme(int id, Dictionary<string, string> values, IEnumerable<string> slots,
            Dictionary<string, HouseColourSchemes.DerivedShade> derived)
        {
            Id = id;
            this.values = values;
            this.derived = derived;
            colourSlots = new HashSet<string>(slots);
            colourSlots.Remove(HouseColourSchemes.RoofStyleSlot);
            values.TryGetValue(NameKey, out var name);
            Name = name;
            values.TryGetValue(HouseColourSchemes.RoofStyleSlot, out var roofStyle);
            RoofStyle = roofStyle;
        }

        /// <summary>The raw value of a slot (a #RRGGBB colour, or the roof style).</summary>
        public bool TryGetSlotValue(string slot, out string value)
        {
            value = null;
            return slot != null && values.TryGetValue(slot, out value) && value != null;
        }

        /// <summary>The #RRGGBB colour an exported material takes in this
        /// scheme: <c>DH_&lt;colour slot&gt;</c> is the slot's colour,
        /// <c>DH_&lt;derived shade&gt;</c> its slot's colour times the shade's
        /// factor. Any other name is scheme-independent: false, leave it.</summary>
        public bool TryGetMaterialHex(string materialName, out string hex)
        {
            hex = null;
            if (materialName == null || !materialName.StartsWith(HouseColourSchemes.MaterialPrefix, StringComparison.Ordinal))
                return false;
            var key = materialName.Substring(HouseColourSchemes.MaterialPrefix.Length);
            if (colourSlots.Contains(key)) return TryGetSlotValue(key, out hex);
            if (derived.TryGetValue(key, out var shade) && TryGetSlotValue(shade.Slot, out var baseHex))
            {
                hex = HouseColourSchemes.Scale(baseHex, shade.Factor);
                return true;
            }

            return false;
        }
    }
}
