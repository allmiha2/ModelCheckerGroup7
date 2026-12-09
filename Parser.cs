using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ModelChecker
{
    public class Lts
    {
        public int InitialState { get; }
        public int NumStates { get; }

        // action -> target state -> source states
        public Dictionary<string, Dictionary<int, List<int>>> Predecessors { get; } = new();
        // action -> source state -> target states
        public Dictionary<string, Dictionary<int, List<int>>> Successors { get; } = new();

        public Lts(int initialState, int numStates)
        {
            InitialState = initialState;
            NumStates = numStates;
        }

        public void AddTransition(int source, string action, int target)
        {
            Add(Predecessors, action, target, source);
            Add(Successors, action, source, target);
        }

        private static void Add(Dictionary<string, Dictionary<int, List<int>>> map,
                                string action, int key, int value)
        {
            if (!map.TryGetValue(action, out var byState))
                map[action] = byState = new();
            if (!byState.TryGetValue(key, out var list))
                byState[key] = list = new();
            list.Add(value);
        }
    }

    public abstract record Formula
    {
        public int NestingDepth => this switch
        {
            True => 0,
            False => 0,
            Var => 0,
            And a => Math.Max(a.Left.NestingDepth, a.Right.NestingDepth),
            Or o => Math.Max(o.Left.NestingDepth, o.Right.NestingDepth),
            Diamond d => d.Sub.NestingDepth,
            Box b => b.Sub.NestingDepth,
            Mu m => 1 + m.Sub.NestingDepth,
            Nu n => 1 + n.Sub.NestingDepth,
            _ => 0
        };
    }
    public sealed record True : Formula;
    public sealed record False : Formula;
    public sealed record Var(string Name) : Formula;
    public sealed record And(Formula Left, Formula Right) : Formula;
    public sealed record Or(Formula Left, Formula Right) : Formula;
    public sealed record Diamond(string Action, Formula Sub) : Formula;
    public sealed record Box(string Action, Formula Sub) : Formula;
    public sealed record Mu(string Var, Formula Sub) : Formula;
    public sealed record Nu(string Var, Formula Sub) : Formula;

    public static class AutParser
    {
        public static Lts ParseFile(string filePath)
        {
            var lines = File.ReadLines(filePath)
                            .Select(l => l.Trim())
                            .Where(l => l.Length > 0)
                            .ToList();

            if (lines.Count == 0)
                throw new FormatException("The .aut file is empty.");

            Lts lts = ParseHeader(lines[0]);
            foreach (string line in lines.Skip(1))
                ParseTransition(line, lts);
            return lts;
        }

        // des (initial, numTransitions, numStates)
        private static Lts ParseHeader(string line)
        {
            int open = line.IndexOf('('), close = line.LastIndexOf(')');
            if (!line.StartsWith("des") || open < 0 || close <= open)
                throw new FormatException($"Invalid header '{line}'.");

            string[] parts = line.Substring(open + 1, close - open - 1).Split(',');
            if (parts.Length != 3)
                throw new FormatException("Header must have 3 numbers.");

            return new Lts(int.Parse(parts[0]), int.Parse(parts[2]));
        }

        // (source, "label", target)
        private static void ParseTransition(string line, Lts lts)
        {
            int first = line.IndexOf(','), last = line.LastIndexOf(',');
            if (!line.StartsWith("(") || !line.EndsWith(")") || first < 0 || last <= first)
                throw new FormatException($"Invalid transition '{line}'.");

            int source = int.Parse(line.Substring(1, first - 1));
            string label = line.Substring(first + 1, last - first - 1).Trim().Trim('"');
            int target = int.Parse(line.Substring(last + 1, line.Length - last - 2));

            lts.AddTransition(source, label, target);
        }
    }

    public static class FormulaParser
    {
        public static Formula ParseFile(string filePath) => Parse(File.ReadAllText(filePath));

        public static Formula Parse(string input) => new Parser(input).Run();

        private sealed class Parser
        {
            private readonly string I;   // input
            private int i;               // current position

            public Parser(string input) { I = input; }

            private char Cur => i < I.Length ? I[i] : '\0';

            private FormatException Error(string expected) =>
                new($"Expected {expected} at position {i}.");

            public Formula Run()
            {
                SkipWhitespace();
                Formula f = ParseFormula();
                if (i < I.Length) throw Error("end of input");
                return f;
            }

            private Formula ParseFormula()
            {
                switch (Cur)
                {
                    case 't': Expect("true");  SkipWhitespace(); return new True();
                    case 'f': Expect("false"); SkipWhitespace(); return new False();
                    case >= 'A' and <= 'Z': return ParseVar();
                    case '(': return ParseLogicFormula();
                    case 'm': return ParseFixpoint("mu");
                    case 'n': return ParseFixpoint("nu");
                    case '<': return ParseModal('<', '>');
                    case '[': return ParseModal('[', ']');
                    default: throw Error("formula");
                }
            }

            private Var ParseVar()
            {
                if (Cur < 'A' || Cur > 'Z') throw Error("recursion variable");
                var v = new Var(Cur.ToString());
                i++;
                SkipWhitespace();
                return v;
            }

            private Formula ParseLogicFormula()
            {
                Expect("(");
                SkipWhitespace();
                Formula left = ParseFormula();

                string op = Cur == '&' ? "&&" : Cur == '|' ? "||" : throw Error("'&&' or '||'");
                Expect(op);
                SkipWhitespace();

                Formula right = ParseFormula();
                Expect(")");
                SkipWhitespace();

                return op == "&&" ? new And(left, right) : new Or(left, right);
            }

            private Formula ParseFixpoint(string keyword)
            {
                Expect(keyword);
                RequireWhitespace();
                string name = ParseVar().Name;
                Expect(".");
                SkipWhitespace();
                Formula sub = ParseFormula();
                return keyword == "mu" ? new Mu(name, sub) : new Nu(name, sub);
            }

            // <a>f  or  [a]f
            private Formula ParseModal(char open, char close)
            {
                Expect(open.ToString());
                SkipWhitespace();
                string action = ParseActionName();
                Expect(close.ToString());
                SkipWhitespace();
                Formula sub = ParseFormula();
                return open == '<' ? new Diamond(action, sub) : new Box(action, sub);
            }

            private string ParseActionName()
            {
                int start = i;
                if (Cur < 'a' || Cur > 'z') throw Error("action name");
                i++;
                while ((Cur >= 'a' && Cur <= 'z') || (Cur >= '0' && Cur <= '9') || Cur == '_') i++;
                return I.Substring(start, i - start);
            }

            private void Expect(string e)
            {
                if (string.CompareOrdinal(I, i, e, 0, e.Length) != 0)
                    throw Error($"'{e}'");
                i += e.Length;
            }

            private void SkipWhitespace()
            {
                while (i < I.Length)
                {
                    if (char.IsWhiteSpace(I[i])) i++;
                    else if (I[i] == '%') { while (i < I.Length && I[i] != '\n') i++; }
                    else break;
                }
            }

            private void RequireWhitespace()
            {
                if (!char.IsWhiteSpace(Cur) && Cur != '%') throw Error("whitespace");
                SkipWhitespace();
            }

        }
    }
}