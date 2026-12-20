// =====================================================================
//  Foad Pen : modèle de l'éditeur visuel de formules.
//
//  Une formule reste stockée en texte LaTeX simplifié (le format lu par
//  MathRender). Ce fichier transforme ce texte en arbre éditable (lignes,
//  textes, fractions, racines, exposants, parenthèses...) et le réécrit.
//
//  Règle de fidélité : chaque élément garde le texte exact dont il vient
//  (Raw). Tant qu'un élément n'est pas modifié, il est réécrit tel quel ;
//  relire puis réécrire une formule sans la toucher redonne donc le même
//  texte, caractère pour caractère. Ce que l'éditeur ne sait pas montrer
//  en cases devient un bloc intact (FRaw), recopié sans changement.
//
//  Aucune dépendance WPF : ce fichier se teste seul.
// =====================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FoadPen
{
    public abstract class FNode
    {
        public FRow Parent;
        public string Raw;      // texte source exact (null pour un élément créé dans l'éditeur)
        public bool Dirty;      // modifié depuis la lecture : réécrit au lieu d'être recopié

        public abstract void WriteFresh(StringBuilder sb);

        public void Write(StringBuilder sb)
        {
            if (!Dirty && Raw != null) FormulaText.Append(sb, Raw);
            else WriteFresh(sb);
        }

        /// <summary>Lignes éditables contenues, dans l'ordre de lecture.</summary>
        public virtual IEnumerable<FRow> Rows() { yield break; }

        /// <summary>Ligne qui reçoit la sélection ou le curseur à l'insertion.</summary>
        public virtual FRow PrimaryRow() { return null; }

        /// <summary>Marque l'élément et tous ses parents comme modifiés.</summary>
        public void Touch()
        {
            Dirty = true;
            FRow r = Parent;
            while (r != null)
            {
                r.Dirty = true;
                if (r.Owner == null) break;
                r.Owner.Dirty = true;
                r = r.Owner.Parent;
            }
        }
    }

    /// <summary>Suite horizontale d'éléments.</summary>
    public class FRow
    {
        public readonly List<FNode> Items = new List<FNode>();
        public FNode Owner;     // structure qui contient la ligne (null pour la ligne principale)
        public string Raw;
        public bool Dirty;

        public string Write()
        {
            StringBuilder sb = new StringBuilder();
            Write(sb);
            return sb.ToString();
        }

        public void Write(StringBuilder sb)
        {
            if (!Dirty && Raw != null) { FormulaText.Append(sb, Raw); return; }
            foreach (FNode n in Items) n.Write(sb);
        }

        public void Touch()
        {
            Dirty = true;
            if (Owner != null) Owner.Touch();
        }

        public FText FirstText()
        {
            foreach (FNode n in Items) { FText t = n as FText; if (t != null) return t; }
            return null;
        }

        public FText LastText()
        {
            for (int k = Items.Count - 1; k >= 0; k--) { FText t = Items[k] as FText; if (t != null) return t; }
            return null;
        }

        public bool IsEmpty
        {
            get
            {
                foreach (FNode n in Items) { FText t = n as FText; if (t == null || t.Display.Length > 0) return false; }
                return true;
            }
        }
    }

    /// <summary>Texte simple, tapé directement (lettres, chiffres, symboles affichés tels quels).</summary>
    public class FText : FNode
    {
        public string Display = "";
        public FText() { }
        public FText(string display) { Display = display ?? ""; }
        public override void WriteFresh(StringBuilder sb) { FormulaText.Append(sb, FormulaText.Latexify(Display)); }
    }

    public class FFrac : FNode
    {
        public string Cmd = "frac";
        public FRow Num = new FRow(), Den = new FRow();
        public override IEnumerable<FRow> Rows() { yield return Num; yield return Den; }
        public override FRow PrimaryRow() { return Num; }
        public override void WriteFresh(StringBuilder sb)
        {
            FormulaText.Append(sb, "\\" + Cmd + "{");
            sb.Append(Num.Write()).Append("}{").Append(Den.Write()).Append('}');
        }
    }

    public class FSqrt : FNode
    {
        public FRow Index;      // null : racine carrée
        public FRow Body = new FRow();
        public override IEnumerable<FRow> Rows() { if (Index != null) yield return Index; yield return Body; }
        public override FRow PrimaryRow() { return Body; }
        public override void WriteFresh(StringBuilder sb)
        {
            FormulaText.Append(sb, "\\sqrt");
            if (Index != null) sb.Append('[').Append(Index.Write()).Append(']');
            sb.Append('{').Append(Body.Write()).Append('}');
        }
    }

    /// <summary>Exposant et/ou indice de l'élément qui précède.</summary>
    public class FScript : FNode
    {
        public FRow Sup, Sub;
        public override IEnumerable<FRow> Rows() { if (Sup != null) yield return Sup; if (Sub != null) yield return Sub; }
        public override FRow PrimaryRow() { return Sup ?? Sub; }
        public override void WriteFresh(StringBuilder sb)
        {
            if (Sub != null) sb.Append("_{").Append(Sub.Write()).Append('}');
            if (Sup != null) sb.Append("^{").Append(Sup.Write()).Append('}');
        }
    }

    /// <summary>\left( ... \right) : délimiteurs qui s'adaptent à la hauteur.</summary>
    public class FParen : FNode
    {
        public string Left = "(", Right = ")";   // délimiteurs tels qu'écrits : "(", "[", "\{", "." ...
        public FRow Body = new FRow();
        public override IEnumerable<FRow> Rows() { yield return Body; }
        public override FRow PrimaryRow() { return Body; }
        public override void WriteFresh(StringBuilder sb)
        {
            FormulaText.Append(sb, "\\left" + Left + " ");
            sb.Append(Body.Write());
            FormulaText.Append(sb, " \\right" + Right);
        }
    }

    /// <summary>Barre, flèche de vecteur, chapeau, point, soulignement.</summary>
    public class FAccent : FNode
    {
        public string Cmd = "bar";
        public FRow Body = new FRow();
        public override IEnumerable<FRow> Rows() { yield return Body; }
        public override FRow PrimaryRow() { return Body; }
        public override void WriteFresh(StringBuilder sb)
        {
            FormulaText.Append(sb, "\\" + Cmd + "{");
            sb.Append(Body.Write()).Append('}');
        }
    }

    /// <summary>Groupe entre accolades : { ... }.</summary>
    public class FGroup : FNode
    {
        public FRow Body = new FRow();
        public override IEnumerable<FRow> Rows() { yield return Body; }
        public override FRow PrimaryRow() { return Body; }
        public override void WriteFresh(StringBuilder sb) { sb.Append('{').Append(Body.Write()).Append('}'); }
    }

    /// <summary>Bloc intact : recopié tel quel (\sum, \ln, \text{...}, espaces spéciaux...).</summary>
    public class FRaw : FNode
    {
        public FRaw(string raw) { Raw = raw; }   // null : le lecteur y place le texte source
        public override void WriteFresh(StringBuilder sb) { FormulaText.Append(sb, Raw ?? ""); }
    }

    // ==================================================================
    public static class FormulaText
    {
        // Espaces LaTeX montrés comme de vrais espaces dans les cases
        const char Thin = '\u2009', Med = '\u2005', Thick = '\u2004', Quad = '\u2003';

        /// <summary>Ajoute un morceau en insérant une espace si une commande (\Delta) serait collée à une lettre.</summary>
        public static void Append(StringBuilder sb, string piece)
        {
            if (string.IsNullOrEmpty(piece)) return;
            if (char.IsLetter(piece[0]) && EndsWithCommand(sb)) sb.Append(' ');
            sb.Append(piece);
        }

        static bool EndsWithCommand(StringBuilder sb)
        {
            int k = sb.Length - 1;
            if (k < 0 || !char.IsLetter(sb[k])) return false;
            while (k >= 0 && char.IsLetter(sb[k])) k--;
            if (k < 0 || sb[k] != '\\') return false;
            // une barre oblique précédée d'une autre (\\) n'ouvre pas de commande
            int slashes = 0;
            while (k >= 0 && sb[k] == '\\') { slashes++; k--; }
            return slashes % 2 == 1;
        }

        /// <summary>Texte affiché dans une case -> LaTeX.</summary>
        public static string Latexify(string display)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in display ?? "")
            {
                string piece;
                switch (c)
                {
                    case '{': piece = "\\{"; break;
                    case '}': piece = "\\}"; break;
                    case Thin: piece = "\\,"; break;
                    case Med: piece = "\\:"; break;
                    case Thick: piece = "\\;"; break;
                    case Quad: piece = "\\quad"; break;
                    default:
                        string name = c > 127 ? MathRender.SymbolCommand(c.ToString()) : null;
                        piece = name != null ? "\\" + name : c.ToString();
                        break;
                }
                Append(sb, piece);
            }
            return sb.ToString();
        }

        public static string SpaceDisplay(string cmd)
        {
            switch (cmd)
            {
                case ",": return Thin.ToString();
                case ":": return Med.ToString();
                case ";": return Thick.ToString();
                case "quad": return Quad.ToString();
            }
            return null;
        }
    }

    // ==================================================================
    //  Lecture du LaTeX. Elle suit pas à pas le lecteur de MathRender, pour
    //  que chaque morceau couvre exactement ce que le rendu en fait.
    // ==================================================================
    public class FormulaParser
    {
        readonly string s;
        int i;
        int depth;

        FormulaParser(string text) { s = text ?? ""; }

        /// <summary>Lit une formule. Ne lève jamais d'erreur : au pire, tout devient un bloc intact.</summary>
        public static FRow Parse(string latex)
        {
            latex = latex ?? "";
            FRow row;
            try
            {
                FormulaParser p = new FormulaParser(latex);
                row = p.Row('\0', false);
                if (p.i < latex.Length) throw new InvalidOperationException("lecture incomplète");
                row.Raw = latex;
            }
            catch (Exception)
            {
                row = new FRow();
                if (latex.Length > 0) row.Items.Add(new FRaw(latex));
                row.Raw = latex;
            }
            FormulaOps.Normalize(row);
            FormulaOps.Link(row);
            return row;
        }

        static readonly HashSet<string> Accents = new HashSet<string>(new string[] {
            "bar", "overline", "vec", "overrightarrow", "hat", "widehat", "dot", "underline" });
        static readonly HashSet<string> RawGroupCmds = new HashSet<string>(new string[] {
            "text", "mathrm", "textrm", "mbox", "operatorname", "textup", "textit", "mathit" });
        static readonly HashSet<string> ArgCmds = new HashSet<string>(new string[] {
            "mathbf", "boldsymbol", "mathcal", "mathbb", "displaystyle", "textstyle" });

        bool AtCmd(string name)
        {
            if (i >= s.Length || s[i] != '\\') return false;
            int n = name.Length;
            if (i + 1 + n > s.Length || string.CompareOrdinal(s, i + 1, name, 0, n) != 0) return false;
            return i + 1 + n >= s.Length || !char.IsLetter(s[i + 1 + n]);
        }

        void SkipSpaces() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        string ReadName()
        {
            int st = i;
            if (i < s.Length && char.IsLetter(s[i])) { while (i < s.Length && char.IsLetter(s[i])) i++; }
            else if (i < s.Length) i++;
            return s.Substring(st, i - st);
        }

        void ReadRawGroup()
        {
            SkipSpaces();
            if (i >= s.Length || s[i] != '{') return;
            int lvl = 0;
            i++;
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '{') lvl++;
                else if (c == '}') { if (lvl == 0) break; lvl--; }
            }
        }

        void ReadDelim()
        {
            SkipSpaces();
            if (i >= s.Length) return;
            if (s[i] == '\\') { i++; ReadName(); return; }
            i++;
        }

        // ---------------------------------------------------------------
        FRow Row(char stop, bool untilRight)
        {
            if (++depth > 60) throw new InvalidOperationException("trop imbriqué");
            FRow row = new FRow();
            int start = i;
            int end = -1;
            while (i < s.Length)
            {
                char ch = s[i];
                if (stop != '\0' && ch == stop) { end = i; i++; break; }
                if (ch == '}' && stop != '}') { int a = i; i++; Add(row, new FRaw("}"), a); continue; }
                if (untilRight && AtCmd("right")) break;
                if (ch == '^' || ch == '_')
                {
                    int a = i;
                    i++;
                    FRow arg = Arg();
                    FScript sc = row.Items.Count > 0 ? row.Items[row.Items.Count - 1] as FScript : null;
                    bool merge = sc != null && (ch == '^' ? sc.Sup == null : sc.Sub == null);
                    if (!merge) { sc = new FScript(); sc.Raw = ""; row.Items.Add(sc); }
                    if (ch == '^') sc.Sup = arg; else sc.Sub = arg;
                    sc.Raw += s.Substring(a, i - a);
                    continue;
                }
                Atom(row);
            }
            if (end < 0) end = i;
            row.Raw = s.Substring(start, end - start);
            depth--;
            return row;
        }

        /// <summary>Argument d'une commande : groupe entre accolades, ou un seul élément.</summary>
        FRow Arg()
        {
            SkipSpaces();
            if (i >= s.Length) { FRow empty = new FRow(); empty.Raw = ""; return empty; }
            if (s[i] == '{') { i++; return Row('}', false); }
            FRow row = new FRow();
            int start = i;
            Atom(row);
            row.Raw = s.Substring(start, i - start);
            return row;
        }

        void Add(FRow row, FNode n, int start)
        {
            if (n.Raw == null) n.Raw = s.Substring(start, i - start);
            row.Items.Add(n);
        }

        void AddText(FRow row, string display, int start)
        {
            string raw = s.Substring(start, i - start);
            FText last = row.Items.Count > 0 ? row.Items[row.Items.Count - 1] as FText : null;
            if (last == null) { last = new FText(); last.Raw = ""; row.Items.Add(last); }
            last.Display += display;
            last.Raw += raw;
        }

        /// <summary>Lit exactement un élément, comme MathRender.Parser.Atom.</summary>
        void Atom(FRow row)
        {
            int a = i;
            char ch = s[i];
            if (char.IsWhiteSpace(ch)) { i++; AddText(row, ch.ToString(), a); return; }
            if (ch == '{')
            {
                i++;
                FGroup g = new FGroup();
                g.Body = Row('}', false);
                Add(row, g, a);
                return;
            }
            if (ch == '\\') { i++; Command(row, ReadName(), a); return; }
            if (char.IsDigit(ch) || ((ch == '.' || ch == ',') && i + 1 < s.Length && char.IsDigit(s[i + 1]) && i > 0 && char.IsDigit(s[i - 1])))
            {
                while (i < s.Length && (char.IsDigit(s[i]) || ((s[i] == '.' || s[i] == ',') && i + 1 < s.Length && char.IsDigit(s[i + 1])))) i++;
                AddText(row, s.Substring(a, i - a), a);
                return;
            }
            i++;
            AddText(row, ch.ToString(), a);
        }

        void Command(FRow row, string name, int a)
        {
            switch (name)
            {
                case "frac": case "dfrac": case "tfrac":
                {
                    FFrac f = new FFrac();
                    f.Cmd = name;
                    f.Num = Arg();
                    f.Den = Arg();
                    Add(row, f, a);
                    return;
                }
                case "sqrt":
                {
                    FSqrt r = new FSqrt();
                    SkipSpaces();
                    if (i < s.Length && s[i] == '[') { i++; r.Index = Row(']', false); }
                    r.Body = Arg();
                    Add(row, r, a);
                    return;
                }
                case "left":
                {
                    FParen p = new FParen();
                    int d = i; ReadDelim(); p.Left = s.Substring(d, i - d).Trim();
                    p.Body = Row('\0', true);
                    p.Right = ".";
                    if (AtCmd("right")) { i += 6; d = i; ReadDelim(); p.Right = s.Substring(d, i - d).Trim(); }
                    if (p.Left.Length == 0) p.Left = ".";
                    if (p.Right.Length == 0) p.Right = ".";
                    Add(row, p, a);
                    return;
                }
                case "right": ReadDelim(); Add(row, new FRaw(null), a); return;
            }
            if (Accents.Contains(name))
            {
                FAccent ac = new FAccent();
                ac.Cmd = name;
                ac.Body = Arg();
                Add(row, ac, a);
                return;
            }
            if (RawGroupCmds.Contains(name)) { ReadRawGroup(); Add(row, new FRaw(null), a); return; }
            if (ArgCmds.Contains(name)) { Arg(); Add(row, new FRaw(null), a); return; }
            if (name == "{" || name == "}") { AddText(row, name, a); return; }
            string sp = FormulaText.SpaceDisplay(name);
            if (sp != null) { AddText(row, sp, a); return; }
            string ch = MathRender.SymbolChar(name);
            // seuls les symboles qui se réécrivent à l'identique deviennent du texte modifiable
            if (ch != null && MathRender.SymbolCommand(ch) != null && ch.Length == 1 && ch[0] > 127)
            {
                AddText(row, ch, a);
                return;
            }
            Add(row, new FRaw(null), a);
        }
    }

    // ==================================================================
    //  Opérations de l'éditeur (insertion, suppression, normalisation).
    // ==================================================================
    public static class FormulaOps
    {
        /// <summary>Rétablit les liens parent/ligne dans tout l'arbre.</summary>
        public static void Link(FRow row)
        {
            foreach (FNode n in row.Items)
            {
                n.Parent = row;
                foreach (FRow r in n.Rows()) { r.Owner = n; Link(r); }
            }
        }

        /// <summary>
        /// Garantit une case de texte au début, à la fin et entre deux structures,
        /// et fusionne les textes voisins. N'ajoute rien au LaTeX écrit.
        /// </summary>
        public static void Normalize(FRow row)
        {
            List<FNode> res = new List<FNode>();
            foreach (FNode n in row.Items)
            {
                FText t = n as FText;
                FText prev = res.Count > 0 ? res[res.Count - 1] as FText : null;
                if (t != null && prev != null)
                {
                    if (prev.Raw != null && t.Raw != null && !prev.Dirty && !t.Dirty) prev.Raw += t.Raw;
                    else prev.Dirty = true;
                    prev.Display += t.Display;
                    continue;
                }
                if (t == null && prev == null) res.Add(EmptyText());
                res.Add(n);
                foreach (FRow r in n.Rows()) Normalize(r);
            }
            if (res.Count == 0 || !(res[res.Count - 1] is FText)) res.Add(EmptyText());
            row.Items.Clear();
            row.Items.AddRange(res);
        }

        static FText EmptyText()
        {
            FText t = new FText();
            t.Raw = "";
            return t;
        }

        /// <summary>
        /// Insère une structure dans une case, à la position du curseur. Le texte
        /// sélectionné (start..end) passe dans la ligne principale de la structure.
        /// </summary>
        public static void InsertAt(FText t, int start, int end, FNode node, bool takeSelection)
        {
            FRow row = t.Parent;
            string d = t.Display;
            start = Math.Max(0, Math.Min(start, d.Length));
            end = Math.Max(start, Math.Min(end, d.Length));
            string sel = d.Substring(start, end - start);
            FText right = new FText(d.Substring(end));
            right.Dirty = true;
            t.Display = takeSelection ? d.Substring(0, start) : d.Substring(0, end);
            if (!takeSelection) sel = "";
            t.Touch();
            int at = row.Items.IndexOf(t);
            row.Items.Insert(at + 1, node);
            row.Items.Insert(at + 2, right);
            FRow primary = node.PrimaryRow();
            if (primary != null && sel.Length > 0)
            {
                FText s = new FText(sel);
                s.Dirty = true;
                primary.Items.Insert(0, s);
            }
            node.Dirty = true;
            foreach (FRow r in node.Rows()) r.Dirty = true;
            row.Touch();
            Normalize(row);
            Link(Root(row));
        }

        /// <summary>Supprime une structure (sans garder son contenu).</summary>
        public static void Remove(FNode node)
        {
            FRow row = node.Parent;
            row.Items.Remove(node);
            row.Touch();
            Normalize(row);
            Link(Root(row));
        }

        /// <summary>
        /// Défait une structure en gardant son contenu à sa place
        /// (fraction a/b -> a b, x² -> x2). Renvoie la case où placer le curseur.
        /// </summary>
        public static FText Dissolve(FNode node)
        {
            FRow row = node.Parent;
            int at = row.Items.IndexOf(node);
            List<FNode> content = new List<FNode>();
            foreach (FRow r in node.Rows())
                foreach (FNode n in r.Items)
                {
                    n.Dirty = true;
                    content.Add(n);
                }
            row.Items.RemoveAt(at);
            row.Items.InsertRange(at, content);
            FText before = at > 0 ? row.Items[at - 1] as FText : null;
            row.Touch();
            Normalize(row);
            Link(Root(row));
            return before ?? row.FirstText();
        }

        public static FRow Root(FRow row)
        {
            while (row.Owner != null && row.Owner.Parent != null) row = row.Owner.Parent;
            return row;
        }

        /// <summary>Toutes les cases de texte, dans l'ordre visuel.</summary>
        public static List<FText> Texts(FRow row)
        {
            List<FText> list = new List<FText>();
            CollectTexts(row, list);
            return list;
        }

        static void CollectTexts(FRow row, List<FText> list)
        {
            foreach (FNode n in row.Items)
            {
                FText t = n as FText;
                if (t != null) { list.Add(t); continue; }
                foreach (FRow r in n.Rows()) CollectTexts(r, list);
            }
        }

        /// <summary>Marque tout comme modifié : sert aux tests (réécriture complète).</summary>
        public static void TouchAll(FRow row)
        {
            row.Dirty = true;
            foreach (FNode n in row.Items)
            {
                if (!(n is FRaw)) n.Dirty = true;
                foreach (FRow r in n.Rows()) TouchAll(r);
            }
        }

        public static bool HasRaw(FRow row)
        {
            foreach (FNode n in row.Items)
            {
                if (n is FRaw) return true;
                foreach (FRow r in n.Rows()) if (HasRaw(r)) return true;
            }
            return false;
        }

        /// <summary>Description de la structure, pour comparer deux lectures.</summary>
        public static string Signature(FRow row)
        {
            StringBuilder sb = new StringBuilder();
            Sig(row, sb);
            return sb.ToString();
        }

        static void Sig(FRow row, StringBuilder sb)
        {
            sb.Append('[');
            foreach (FNode n in row.Items)
            {
                FText t = n as FText;
                if (t != null) { if (t.Display.Replace(" ", "").Length > 0) sb.Append('"').Append(t.Display.Replace(" ", "")).Append('"'); continue; }
                FRaw raw = n as FRaw;
                if (raw != null) { sb.Append("raw<").Append(raw.Raw.Trim()).Append('>'); continue; }
                sb.Append(n.GetType().Name);
                FFrac f = n as FFrac; if (f != null) sb.Append(f.Cmd);
                FAccent ac = n as FAccent; if (ac != null) sb.Append(ac.Cmd);
                FParen p = n as FParen; if (p != null) sb.Append(p.Left).Append(p.Right);
                FScript sc = n as FScript; if (sc != null) sb.Append(sc.Sup != null ? "^" : "").Append(sc.Sub != null ? "_" : "");
                FSqrt q = n as FSqrt; if (q != null && q.Index != null) sb.Append("n");
                foreach (FRow r in n.Rows()) Sig(r, sb);
            }
            sb.Append(']');
        }
    }
    // ==================================================================
    //  Contenu de la palette de l'éditeur visuel (données seules).
    // ==================================================================
    public static class FormulaPalette
    {
        // Palette visuelle, par onglets. Chaque élément : { libellé, clé, bulle d'aide }.
        // Clés : un modèle ("frac"...), une fonction ("fn:ln"), ou un caractère à taper ("sym:π").
        public static readonly string[] GroupNames =
        {
            "Structures", "Analyse", "Chiffres et opérations", "Logique et ensembles", "Lettres grecques"
        };

        public static readonly string[][][] Groups =
        {
            new[]
            {
                M("a/b  Fraction", "frac", "Fraction : une case au numérateur, une au dénominateur"),
                M("x²  Puissance", "pow", "Exposant (touche ^)"),
                M("xᵢ  Indice", "sub", "Indice (touche _)"),
                M("√  Racine", "sqrt", "Racine carrée"),
                M("ⁿ√  Racine n", "nroot", "Racine n-ième"),
                M("( )  Parenthèses", "paren", "Parenthèses qui s'adaptent à la hauteur"),
                M("[ ]  Crochets", "bracket", "Crochets qui s'adaptent à la hauteur"),
                M("|x|  Valeur absolue", "abs", "Valeur absolue"),
                M("x̄  Moyenne", "bar", "Barre (moyenne)"),
                M("v⃗  Vecteur", "vec", "Flèche de vecteur"),
            },
            new[]
            {
                M("lim  Limite", "lim", "Limite : la case sous lim reçoit la variable et sa valeur (x → …)"),
                M("∑  Somme", "sum", "Somme avec bornes"),
                M("∏  Produit", "prod", "Produit avec bornes"),
                M("∫  Intégrale", "int", "Intégrale avec bornes"),
                M("∬  Intégrale double", "iint", "Intégrale double sur un domaine"),
                M("∮  Intégrale fermée", "oint", "Intégrale sur un contour fermé"),
                M("d/dx  Dérivée", "deriv", "Dérivée : d au numérateur, dx au dénominateur, modifiables"),
                M("∂/∂x  Dérivée partielle", "pderiv", "Dérivée partielle, modifiable"),
                M("ln", "fn:ln", "Logarithme népérien"),
                M("log", "fn:log", "Logarithme décimal"),
                M("exp", "fn:exp", "Exponentielle"),
                M("sin", "fn:sin", "Sinus"),
                M("cos", "fn:cos", "Cosinus"),
                M("tan", "fn:tan", "Tangente"),
                M("max", "fn:max", "Maximum"),
                M("min", "fn:min", "Minimum"),
                S("∞"), S("∂"), S("∇"), S("→"), S("′"), S("≈"), S("∝"),
            },
            Syms("0 1 2 3 4 5 6 7 8 9 , + − × · ÷ = ≠ ≃ ≡ < > ≤ ≥ ± ∓ ( ) [ ] ° % ‰"),
            Syms("∈ ∉ ⊂ ⊆ ∪ ∩ ∅ ∀ ∃ ⇒ ⇔ ∼ ≪ ≫ ⊥ ∥ ∠"),
            Syms("α β γ δ ε ζ η θ ι κ λ μ ν ξ π ρ σ τ υ φ χ ψ ω Γ Δ Θ Λ Ξ Π Σ Υ Φ Ψ Ω"),
        };

        static string[] M(string label, string key, string tip) { return new[] { label, key, tip }; }
        static string[] S(string ch) { return new[] { ch, "sym:" + ch, null }; }
        static string[][] Syms(string list)
        {
            return list.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(c => S(c)).ToArray();
        }

        /// <summary>Toutes les clés de la palette (sert aux tests : aucune en double).</summary>
        public static IEnumerable<string> AllKeys() { return Groups.SelectMany(g => g.Select(m => m[1])); }

    }

    // ==================================================================
    //  Ce que pose chaque élément de la palette (sans WPF, donc testable).
    // ==================================================================
    public static class FormulaPlacement
    {
        /// <summary>
        /// Pose l'élément <paramref name="key"/> dans la case t, entre start et end (la
        /// sélection, souvent vide). Renvoie la case et la position où placer le curseur.
        /// Faux si la clé est inconnue (rien n'est changé).
        /// </summary>
        public static bool Place(FText t, int start, int end, string key, out FText focus, out int caret)
        {
            focus = t;
            caret = start;
            if (t == null || t.Parent == null || string.IsNullOrEmpty(key)) return false;
            string d = t.Display;
            start = Math.Max(0, Math.Min(start, d.Length));
            end = Math.Max(start, Math.Min(end, d.Length));

            if (key.StartsWith("sym:"))
            {
                string sym = key.Substring(4);
                if (sym.Length == 0) return false;
                t.Display = d.Substring(0, start) + sym + d.Substring(end);
                t.Touch();
                caret = start + sym.Length;
                return true;
            }

            FNode node;
            bool takeSelection = true;
            string bounds = null;           // bornes à poser après un grand opérateur : "sub", "subsup"
            FText prefillFocus = null;
            switch (key)
            {
                case "frac": node = new FFrac(); break;
                case "pow": { FScript sc = new FScript(); sc.Sup = new FRow(); node = sc; takeSelection = false; break; }
                case "sub": { FScript sc = new FScript(); sc.Sub = new FRow(); node = sc; takeSelection = false; break; }
                case "sqrt": node = new FSqrt(); break;
                case "nroot": { FSqrt q = new FSqrt(); q.Index = new FRow(); node = q; break; }
                case "paren": node = new FParen(); break;
                case "bracket": { FParen p = new FParen(); p.Left = "["; p.Right = "]"; node = p; break; }
                case "abs": { FParen p = new FParen(); p.Left = "|"; p.Right = "|"; node = p; break; }
                case "bar": case "vec": case "hat": { FAccent a = new FAccent(); a.Cmd = key; node = a; break; }
                case "sum": case "prod": case "int": node = new FRaw("\\" + key); takeSelection = false; bounds = "subsup"; break;
                case "iint": case "oint": node = new FRaw("\\" + key); takeSelection = false; bounds = "sub"; break;
                case "lim": node = new FRaw("\\lim"); takeSelection = false; bounds = "lim"; break;
                case "deriv": case "pderiv":
                {
                    string dd = key == "deriv" ? "d" : "∂";
                    FFrac f = new FFrac();
                    prefillFocus = Prefill(f.Num, dd);
                    Prefill(f.Den, dd + "x");
                    node = f;
                    takeSelection = false;
                    break;
                }
                default:
                    if (!key.StartsWith("fn:") || key.Length < 4) return false;
                    node = new FRaw("\\" + key.Substring(3));
                    takeSelection = false;
                    break;
            }
            bool hadSelection = takeSelection && end > start;
            FormulaOps.InsertAt(t, takeSelection ? start : end, end, node, takeSelection);

            caret = 0;
            if (bounds != null)
            {
                FText after = NextText(node);
                FScript sc = new FScript();
                sc.Sub = new FRow();
                if (bounds == "subsup") sc.Sup = new FRow();
                FText limText = bounds == "lim" ? Prefill(sc.Sub, "x→") : null;
                FormulaOps.InsertAt(after, 0, 0, sc, false);
                focus = sc.Sub.FirstText();
                if (limText != null) caret = focus.Display.Length;   // on tape directement la valeur visée
            }
            else if (node is FRaw) focus = NextText(node);
            else if (prefillFocus != null) { focus = prefillFocus; caret = focus.Display.Length; }
            else if (node is FFrac && hadSelection) focus = ((FFrac)node).Den.FirstText();   // numérateur déjà rempli
            else if (node is FSqrt && ((FSqrt)node).Index != null && !hadSelection) focus = ((FSqrt)node).Index.FirstText();
            else
            {
                FRow primary = node.PrimaryRow();
                focus = primary != null ? primary.LastText() : NextText(node);
                if (hadSelection && focus != null) caret = focus.Display.Length;
            }
            if (focus == null) focus = FormulaOps.Root(t.Parent ?? node.Parent).LastText();
            return true;
        }

        static FText Prefill(FRow row, string text)
        {
            FText f = new FText(text);
            f.Dirty = true;
            row.Items.Add(f);
            return f;
        }

        static FText NextText(FNode n)
        {
            FRow row = n.Parent;
            int k = row.Items.IndexOf(n);
            return k + 1 < row.Items.Count ? row.Items[k + 1] as FText : row.LastText();
        }
    }
}
