using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ComandProject.Prolog
{
    // ──────────────────────────────────────────────
    //  Term types
    // ──────────────────────────────────────────────

    public abstract class Term
    {
        public abstract Term Apply(Substitution s);
        public abstract HashSet<string> Variables();
        public abstract override string ToString();
        public abstract override bool Equals(object obj);
        public abstract override int GetHashCode();
    }

    /// <summary>Atom (lowercase identifier or quoted string)</summary>
    public class Atom : Term
    {
        public string Value { get; }

        public Atom(string value) { Value = value; }

        public override Term Apply(Substitution s) => this;
        public override HashSet<string> Variables() => new HashSet<string>();
        public override string ToString() => Value;
        public override bool Equals(object obj) => obj is Atom a && a.Value == Value;
        public override int GetHashCode() => Value.GetHashCode();
    }

    /// <summary>Numeric literal</summary>
    public class Number : Term
    {
        public int Value { get; }

        public Number(int value) { Value = value; }

        public override Term Apply(Substitution s) => this;
        public override HashSet<string> Variables() => new HashSet<string>();
        public override string ToString() => Value.ToString();
        public override bool Equals(object obj) => obj is Number n && n.Value == Value;
        public override int GetHashCode() => Value.GetHashCode();
    }

    /// <summary>Variable (uppercase identifier)</summary>
    public class Variable : Term
    {
        public string Name { get; }

        public Variable(string name) { Name = name; }

        public override Term Apply(Substitution s)
        {
            var resolved = s.Resolve(Name);
            return resolved is Variable v && v.Name == Name ? this : resolved.Apply(s);
        }

        public override HashSet<string> Variables()
        {
            var set = new HashSet<string>();
            set.Add(Name);
            return set;
        }

        public override string ToString() => Name;
        public override bool Equals(object obj) => obj is Variable v && v.Name == Name;
        public override int GetHashCode() => Name.GetHashCode();
    }

    /// <summary>Compound term: functor(args...)</summary>
    public class Compound : Term
    {
        public string Functor { get; }
        public Term[] Args { get; }

        public Compound(string functor, params Term[] args)
        {
            Functor = functor;
            Args = args;
        }

        public override Term Apply(Substitution s)
        {
            return new Compound(Functor, Args.Select(a => a.Apply(s)).ToArray());
        }

        public override HashSet<string> Variables()
        {
            var set = new HashSet<string>();
            foreach (var arg in Args)
                set.UnionWith(arg.Variables());
            return set;
        }

        public override string ToString()
        {
            if (Args.Length == 0) return Functor;
            return $"{Functor}({string.Join(", ", Args.Select(a => a.ToString()))})";
        }

        public override bool Equals(object obj)
        {
            if (obj is Compound c && c.Functor == Functor && c.Args.Length == Args.Length)
            {
                for (int i = 0; i < Args.Length; i++)
                    if (!Args[i].Equals(c.Args[i])) return false;
                return true;
            }
            return false;
        }

        public override int GetHashCode()
        {
            int hash = Functor.GetHashCode();
            foreach (var a in Args) hash = hash * 31 + a.GetHashCode();
            return hash;
        }
    }

    /// <summary>Prolog list [a, b, c] — represented as nested compound .(Head, Tail) with [] atom</summary>
    public static class ListTerm
    {
        public static readonly Atom Empty = new Atom("[]");

        public static Term Create(params Term[] elements)
        {
            Term result = Empty;
            for (int i = elements.Length - 1; i >= 0; i--)
                result = new Compound(".", elements[i], result);
            return result;
        }

        public static Term[] ToArray(Term list)
        {
            var result = new List<Term>();
            while (list is Compound c && c.Functor == "." && c.Args.Length == 2)
            {
                result.Add(c.Args[0]);
                list = c.Args[1];
            }
            return result.ToArray();
        }
    }

    // ──────────────────────────────────────────────
    //  Substitution (variable bindings)
    // ──────────────────────────────────────────────

    public class Substitution
    {
        private readonly Dictionary<string, Term> _bindings;

        public Substitution()
        {
            _bindings = new Dictionary<string, Term>();
        }

        public Substitution(Substitution other)
        {
            _bindings = new Dictionary<string, Term>(other._bindings);
        }

        public Term Resolve(string varName)
        {
            if (_bindings.TryGetValue(varName, out var val))
            {
                if (val is Variable v && v.Name != varName)
                    return Resolve(v.Name);
                return val;
            }
            return new Variable(varName);
        }

        public void Bind(string varName, Term value)
        {
            _bindings[varName] = value;
        }

        public Substitution Clone() => new Substitution(this);

        public override string ToString()
        {
            var pairs = _bindings.Select(kv => $"{kv.Key}={kv.Value}");
            return $"{{{string.Join(", ", pairs)}}}";
        }

        public Dictionary<string, Term> Bindings => _bindings;
    }

    // ──────────────────────────────────────────────
    //  Unification algorithm
    // ──────────────────────────────────────────────

    public static class Unifier
    {
        /// <summary>
        /// Attempt to unify two terms. Returns a new Substitution on success, null on failure.
        /// </summary>
        public static Substitution Unify(Term a, Term b, Substitution s)
        {
            a = a.Apply(s);
            b = b.Apply(s);

            if (a.Equals(b)) return s;

            if (a is Variable va)
            {
                if (OccursCheck(va.Name, b, s)) return null;
                var s2 = s.Clone();
                s2.Bind(va.Name, b);
                return s2;
            }

            if (b is Variable vb)
            {
                if (OccursCheck(vb.Name, a, s)) return null;
                var s2 = s.Clone();
                s2.Bind(vb.Name, a);
                return s2;
            }

            if (a is Compound ca && b is Compound cb && ca.Functor == cb.Functor && ca.Args.Length == cb.Args.Length)
            {
                var current = s;
                for (int i = 0; i < ca.Args.Length; i++)
                {
                    current = Unify(ca.Args[i], cb.Args[i], current);
                    if (current == null) return null;
                }
                return current;
            }

            if (a is Number na && b is Number nb && na.Value == nb.Value) return s;

            return null;
        }

        private static bool OccursCheck(string varName, Term term, Substitution s)
        {
            term = term.Apply(s);
            if (term is Variable v && v.Name == varName) return true;
            if (term is Compound c)
                return c.Args.Any(a => OccursCheck(varName, a, s));
            return false;
        }
    }

    // ──────────────────────────────────────────────
    //  Rule representation
    // ──────────────────────────────────────────────

    public class Rule
    {
        public Compound Head { get; }
        public Compound[] Body { get; }  // Goals in the body

        public Rule(Compound head, Compound[] body)
        {
            Head = head;
            Body = body;
        }

        public bool IsFact => Body.Length == 0;

        public override string ToString()
        {
            if (IsFact) return $"{Head}.";
            return $"{Head} :- {string.Join(", ", Body.Select(b => b.ToString()))}.";
        }
    }

    // ──────────────────────────────────────────────
    //  Prolog Parser
    // ──────────────────────────────────────────────

    public class PrologParser
    {
        private readonly string _text;
        private int _pos;

        public PrologParser(string text)
        {
            _text = text;
            _pos = 0;
        }

        public List<Rule> ParseAll()
        {
            var rules = new List<Rule>();
            SkipWhitespaceAndComments();
            while (_pos < _text.Length)
            {
                rules.Add(ParseRule());
                SkipWhitespaceAndComments();
            }
            return rules;
        }

        private Rule ParseRule()
        {
            var head = ParseCompound();
            SkipWhitespace();
            if (Peek() == '.' || Peek() == '\0')
            {
                Expect('.');
                return new Rule(head, Array.Empty<Compound>());
            }
            else
            {
                ExpectString(":-");
                SkipWhitespace();
                var body = ParseGoalList();
                Expect('.');
                return new Rule(head, body);
            }
        }

        private Compound[] ParseGoalList()
        {
            var goals = new List<Compound>();
            goals.Add(ParseCompound());
            SkipWhitespace();
            while (Peek() == ',')
            {
                _pos++;
                SkipWhitespace();
                goals.Add(ParseCompound());
                SkipWhitespace();
            }
            return goals.ToArray();
        }

        private Term ParseTerm()
        {
            SkipWhitespace();
            char c = Peek();

            if (c == '[')
            {
                return ParseList();
            }
            else if (c == '\'')
            {
                _pos++;
                int start = _pos;
                while (_pos < _text.Length && _text[_pos] != '\'') _pos++;
                string val = _text.Substring(start, _pos - start);
                _pos++; // skip closing quote
                return new Atom(val);
            }
            else if (char.IsUpper(c) || c == '_')
            {
                return ParseVariable();
            }
            else if (char.IsDigit(c) || c == '-')
            {
                return ParseNumber();
            }
            else if (char.IsLower(c))
            {
                return ParseCompoundOrAtom();
            }
            else if (c == '(')
            {
                return ParseCompound();
            }

            throw new Exception($"Unexpected character '{c}' at position {_pos}");
        }

        private Term ParseList()
        {
            _pos++; // skip [
            SkipWhitespace();
            if (Peek() == ']')
            {
                _pos++;
                return ListTerm.Empty;
            }

            var elements = new List<Term>();
            elements.Add(ParseTerm());
            SkipWhitespace();
            while (Peek() == ',')
            {
                _pos++;
                SkipWhitespace();
                elements.Add(ParseTerm());
                SkipWhitespace();
            }

            // Check for tail: [H|T]
            Term tail = ListTerm.Empty;
            if (Peek() == '|')
            {
                _pos++;
                SkipWhitespace();
                tail = ParseTerm();
                SkipWhitespace();
            }

            Expect(']');

            Term result = tail;
            for (int i = elements.Count - 1; i >= 0; i--)
                result = new Compound(".", elements[i], result);
            return result;
        }

        private Compound ParseCompoundOrAtom()
        {
            int start = _pos;
            while (_pos < _text.Length && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] == '_'))
                _pos++;
            string name = _text.Substring(start, _pos - start);
            SkipWhitespace();

            if (Peek() == '(')
            {
                _pos++;
                SkipWhitespace();
                var args = new List<Term>();

                if (Peek() != ')')
                {
                    args.Add(ParseTerm());
                    SkipWhitespace();
                    while (Peek() == ',')
                    {
                        _pos++;
                        SkipWhitespace();
                        args.Add(ParseTerm());
                        SkipWhitespace();
                    }
                }
                Expect(')');
                return new Compound(name, args.ToArray());
            }

            return new Compound(name);
        }

        private Compound ParseCompound()
        {
            Term term = ParseTerm();
            if (term is Compound c) return c;
            if (term is Atom a) return new Compound(a.Value);
            throw new Exception($"Expected compound term, got {term}");
        }

        private Variable ParseVariable()
        {
            int start = _pos;
            if (_text[_pos] == '_' && (_pos + 1 >= _text.Length || !char.IsLetterOrDigit(_text[_pos + 1])))
            {
                _pos++;
                return new Variable("_");  // anonymous variable
            }
            while (_pos < _text.Length && (char.IsLetterOrDigit(_text[_pos]) || _text[_pos] == '_'))
                _pos++;
            string name = _text.Substring(start, _pos - start);
            return new Variable(name);
        }

        private Number ParseNumber()
        {
            int start = _pos;
            if (_text[_pos] == '-') _pos++;
            while (_pos < _text.Length && char.IsDigit(_text[_pos])) _pos++;
            return new Number(int.Parse(_text.Substring(start, _pos - start)));
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
                _pos++;
        }

        private void SkipWhitespaceAndComments()
        {
            while (_pos < _text.Length)
            {
                SkipWhitespace();
                if (_pos < _text.Length && _text[_pos] == '%')
                {
                    while (_pos < _text.Length && _text[_pos] != '\n') _pos++;
                    continue;
                }
                if (_pos < _text.Length && _pos + 1 < _text.Length && _text[_pos] == '/' && _text[_pos + 1] == '*')
                {
                    _pos += 2;
                    while (_pos + 1 < _text.Length && !(_text[_pos] == '*' && _text[_pos + 1] == '/'))
                        _pos++;
                    if (_pos + 1 < _text.Length) _pos += 2;
                    continue;
                }
                break;
            }
        }

        private char Peek()
        {
            if (_pos >= _text.Length) return '\0';
            return _text[_pos];
        }

        private void Expect(char c)
        {
            SkipWhitespace();
            if (_pos >= _text.Length || _text[_pos] != c)
                throw new Exception($"Expected '{c}' at position {_pos}, got '{Peek()}'");
            _pos++;
        }

        private void ExpectString(string s)
        {
            for (int i = 0; i < s.Length; i++)
                Expect(s[i]);
        }
    }

    // ──────────────────────────────────────────────
    //  Prolog Engine (query evaluation with backtracking)
    // ──────────────────────────────────────────────

    public class PrologEngine
    {
        private readonly List<Rule> _rules = new List<Rule>();
        private readonly Dictionary<string, Func<Term[], Substitution, IEnumerable<Substitution>>> _builtins;
        private int _varCounter = 0;
        private Random _rng = new Random();

        public PrologEngine()
        {
            _builtins = new Dictionary<string, Func<Term[], Substitution, IEnumerable<Substitution>>>
            {
                ["is"] = BuiltinIs,
                ["<"] = BuiltinLess,
                [">"] = BuiltinGreater,
                ["=<"] = BuiltinLessEq,
                [">="] = BuiltinGreaterEq,
                ["=:="] = BuiltinNumEq,
                ["=\\="] = BuiltinNumNeq,
                ["="] = BuiltinEq,
                ["\\="] = BuiltinNeq,
                ["write"] = BuiltinWrite,
                ["cut"] = BuiltinCut,
                ["random_between"] = BuiltinRandom,
                ["atom_length"] = BuiltinAtomLength,
                ["atom_concat"] = BuiltinAtomConcat,
            };
        }

        /// <summary>Load Prolog source code into the engine</summary>
        public void Consult(string prologSource)
        {
            var parser = new PrologParser(prologSource);
            var rules = parser.ParseAll();
            _rules.AddRange(rules);
        }

        /// <summary>Add a single fact to the database</summary>
        public void Assertz(Compound fact)
        {
            _rules.Add(new Rule(fact, Array.Empty<Compound>()));
        }

        /// <summary>Retract all facts matching a pattern</summary>
        public void RetractAll(Compound pattern)
        {
            _rules.RemoveAll(r => r.Head.Functor == pattern.Functor && r.Head.Args.Length == pattern.Args.Length);
        }

        /// <summary>Clear all dynamic facts with the given functor</summary>
        public void ClearDynamic(string functor)
        {
            _rules.RemoveAll(r => r.Head.Functor == functor);
        }

        /// <summary>Query the knowledge base, returning all solutions</summary>
        public IEnumerable<Substitution> Query(Compound goal)
        {
            return Solve(new[] { goal }, new Substitution());
        }

        /// <summary>Execute a goal, return first solution</summary>
        public Substitution QueryFirst(Compound goal)
        {
            foreach (var s in Solve(new[] { goal }, new Substitution()))
                return s;
            return null;
        }

        /// <summary>Core backtracking solver</summary>
        private IEnumerable<Substitution> Solve(Compound[] goals, Substitution s)
        {
            if (goals.Length == 0)
            {
                yield return s;
                yield break;
            }

            var first = goals[0];
            var rest = goals.Skip(1).ToArray();

            // Check built-in predicates
            if (_builtins.TryGetValue(first.Functor, out var builtin))
            {
                foreach (var s2 in builtin(first.Args, s))
                foreach (var s3 in Solve(rest, s2))
                    yield return s3;
                yield break;
            }

            // User-defined predicates
            foreach (var rule in _rules)
            {
                if (rule.Head.Functor != first.Functor) continue;
                if (rule.Head.Args.Length != first.Args.Length) continue;

                // Rename variables in rule to avoid clashes
                var renamed = RenameRule(rule);
                var s1 = Unifier.Unify(first, renamed.Head, s);
                if (s1 == null) continue;

                var bodyGoals = renamed.Body;
                var allGoals = bodyGoals.Concat(rest).ToArray();

                foreach (var s3 in Solve(allGoals, s1))
                    yield return s3;
            }
        }

        private Rule RenameRule(Rule rule)
        {
            var vars = new Dictionary<string, string>();
            var headVars = rule.Head.Variables();
            var bodyVars = new HashSet<string>();
            foreach (var b in rule.Body) bodyVars.UnionWith(b.Variables());
            var allVars = new HashSet<string>(headVars);
            allVars.UnionWith(bodyVars);

            foreach (var v in allVars)
                vars[v] = $"__{v}_{_varCounter++}";

            Compound RenameCompound(Compound c) =>
                new Compound(c.Functor, c.Args.Select(RenameTerm).ToArray());

            Term RenameTerm(Term t)
            {
                if (t is Variable v)
                {
                    if (v.Name == "_") return v; // anonymous stays anonymous
                    return vars.TryGetValue(v.Name, out var newName) ? new Variable(newName) : v;
                }
                if (t is Compound c) return RenameCompound(c);
                if (t is Number n) return n;
                return t;
            }

            var newHead = RenameCompound(rule.Head);
            var newBody = rule.Body.Select(RenameCompound).ToArray();
            return new Rule(newHead, newBody);
        }

        // ──────────────────────────────────────────────
        //  Built-in predicates
        // ──────────────────────────────────────────────

        private IEnumerable<Substitution> BuiltinIs(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var val = EvaluateExpr(args[1], s);
            if (val == null) yield break;
            var result = Unifier.Unify(args[0], val, s);
            if (result != null) yield return result;
        }

        private IEnumerable<Substitution> BuiltinLess(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value < nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinGreater(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value > nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinLessEq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value <= nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinGreaterEq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value >= nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinNumEq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value == nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinNumNeq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var a = EvaluateExpr(args[0], s);
            var b = EvaluateExpr(args[1], s);
            if (a is Number na && b is Number nb && na.Value != nb.Value)
                yield return s;
        }

        private IEnumerable<Substitution> BuiltinEq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var result = Unifier.Unify(args[0], args[1], s);
            if (result != null) yield return result;
        }

        private IEnumerable<Substitution> BuiltinNeq(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var unifyResult = Unifier.Unify(args[0], args[1], s);
            if (unifyResult == null) yield return s;
        }

        private IEnumerable<Substitution> BuiltinWrite(Term[] args, Substitution s)
        {
            foreach (var arg in args)
                Console.Write(arg.Apply(s).ToString());
            Console.WriteLine();
            yield return s;
        }

        private IEnumerable<Substitution> BuiltinCut(Term[] args, Substitution s)
        {
            // Cut (!) — commits to current branch. Simplification: yield once and stop.
            yield return s;
            yield break;
        }

        private IEnumerable<Substitution> BuiltinRandom(Term[] args, Substitution s)
        {
            if (args.Length != 3) yield break;
            var lo = EvaluateExpr(args[0], s) as Number;
            var hi = EvaluateExpr(args[1], s) as Number;
            if (lo == null || hi == null) yield break;
            int val = _rng.Next(lo.Value, hi.Value + 1);
            var result = Unifier.Unify(args[2], new Number(val), s);
            if (result != null) yield return result;
        }

        private IEnumerable<Substitution> BuiltinAtomLength(Term[] args, Substitution s)
        {
            if (args.Length != 2) yield break;
            var atom = args[0].Apply(s) as Atom;
            if (atom == null) yield break;
            var result = Unifier.Unify(args[1], new Number(atom.Value.Length), s);
            if (result != null) yield return result;
        }

        private IEnumerable<Substitution> BuiltinAtomConcat(Term[] args, Substitution s)
        {
            if (args.Length != 3) yield break;
            var a1 = args[0].Apply(s) as Atom;
            var a2 = args[1].Apply(s) as Atom;
            if (a1 == null || a2 == null) yield break;
            var concat = new Atom(a1.Value + a2.Value);
            var result = Unifier.Unify(args[2], concat, s);
            if (result != null) yield return result;
        }

        /// <summary>Evaluate arithmetic expression (+, -, *, /, mod)</summary>
        private Term EvaluateExpr(Term expr, Substitution s)
        {
            expr = expr.Apply(s);

            if (expr is Number) return expr;
            if (expr is Variable v)
            {
                var resolved = s.Resolve(v.Name);
                if (resolved is Number) return resolved;
                return null;
            }
            if (expr is Compound c)
            {
                var args = c.Args.Select(a => EvaluateExpr(a, s)).ToArray();
                if (args.Any(a => a == null || !(a is Number))) return null;

                int left = ((Number)args[0]).Value;
                if (c.Args.Length == 1)
                {
                    return c.Functor switch
                    {
                        "-" => new Number(-left),
                        _ => null
                    };
                }

                int right = ((Number)args[1]).Value;

                return c.Functor switch
                {
                    "+" => new Number(left + right),
                    "-" => new Number(left - right),
                    "*" => new Number(left * right),
                    "/" => right != 0 ? new Number(left / right) : null,
                    "mod" => right != 0 ? new Number(left % right) : null,
                    _ => null
                };
            }
            return null;
        }
    }
}
