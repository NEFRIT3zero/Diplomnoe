using System.Collections.Generic;

namespace PythonInterpreter
{
    // Базовый узел AST.
    public abstract class AstNode
    {
        public int Line { get; private set; }

        protected AstNode(int line)
        {
            Line = line;
        }
    }

    // Инструкции.
    public abstract class StatementNode : AstNode
    {
        protected StatementNode(int line) : base(line)
        {
        }
    }

    // Выражения.
    public abstract class ExpressionNode : AstNode
    {
        protected ExpressionNode(int line) : base(line)
        {
        }
    }

    // Корневой узел программы.
    public sealed class ProgramNode : AstNode
    {
        public List<StatementNode> Statements { get; private set; }

        public ProgramNode(List<StatementNode> statements)
            : base(1)
        {
            Statements = statements;
        }
    }

    // x = expression
    public sealed class AssignmentNode : StatementNode
    {
        public string Name { get; private set; }

        public ExpressionNode Value { get; private set; }

        public AssignmentNode(
            string name,
            ExpressionNode value,
            int line)
            : base(line)
        {
            Name = name;
            Value = value;
        }
    }

    // Выражение как отдельная инструкция.
    // Например: print("Hello")
    public sealed class ExpressionStatementNode : StatementNode
    {
        public ExpressionNode Expression { get; private set; }

        public ExpressionStatementNode(
            ExpressionNode expression,
            int line)
            : base(line)
        {
            Expression = expression;
        }
    }

    // if / elif / else
    public sealed class IfNode : StatementNode
    {
        public ExpressionNode Condition { get; private set; }

        public List<StatementNode> ThenBranch { get; private set; }

        public List<StatementNode> ElseBranch { get; private set; }

        public IfNode(
            ExpressionNode condition,
            List<StatementNode> thenBranch,
            List<StatementNode> elseBranch,
            int line)
            : base(line)
        {
            Condition = condition;
            ThenBranch = thenBranch;
            ElseBranch = elseBranch;
        }
    }

    // while
    public sealed class WhileNode : StatementNode
    {
        public ExpressionNode Condition { get; private set; }

        public List<StatementNode> Body { get; private set; }

        public WhileNode(
            ExpressionNode condition,
            List<StatementNode> body,
            int line)
            : base(line)
        {
            Condition = condition;
            Body = body;
        }
    }

    // for
    public sealed class ForNode : StatementNode
    {
        public string VariableName { get; private set; }

        public ExpressionNode Iterable { get; private set; }

        public List<StatementNode> Body { get; private set; }

        public ForNode(
            string variableName,
            ExpressionNode iterable,
            List<StatementNode> body,
            int line)
            : base(line)
        {
            VariableName = variableName;
            Iterable = iterable;
            Body = body;
        }
    }

    // def function_name(arg1, arg2):
    public sealed class FunctionDefinitionNode : StatementNode
    {
        public string Name { get; private set; }

        public List<string> Parameters { get; private set; }

        public List<StatementNode> Body { get; private set; }

        public FunctionDefinitionNode(
            string name,
            List<string> parameters,
            List<StatementNode> body,
            int line)
            : base(line)
        {
            Name = name;
            Parameters = parameters;
            Body = body;
        }
    }

    // return expression
    public sealed class ReturnNode : StatementNode
    {
        public ExpressionNode Value { get; private set; }

        public ReturnNode(
            ExpressionNode value,
            int line)
            : base(line)
        {
            Value = value;
        }
    }

    // pass
    public sealed class PassNode : StatementNode
    {
        public PassNode(int line) : base(line)
        {
        }
    }

    // Литерал: число, строка, bool или None.
    public sealed class LiteralNode : ExpressionNode
    {
        public object Value { get; private set; }

        public LiteralNode(object value, int line)
            : base(line)
        {
            Value = value;
        }
    }

    // Имя переменной.
    public sealed class NameNode : ExpressionNode
    {
        public string Name { get; private set; }

        public NameNode(string name, int line)
            : base(line)
        {
            Name = name;
        }
    }

    // Унарное выражение: -x, not x.
    public sealed class UnaryNode : ExpressionNode
    {
        public TokenType Operator { get; private set; }

        public ExpressionNode Operand { get; private set; }

        public UnaryNode(
            TokenType op,
            ExpressionNode operand,
            int line)
            : base(line)
        {
            Operator = op;
            Operand = operand;
        }
    }

    // Бинарное выражение: x + y, x > y.
    public sealed class BinaryNode : ExpressionNode
    {
        public ExpressionNode Left { get; private set; }

        public TokenType Operator { get; private set; }

        public ExpressionNode Right { get; private set; }

        public BinaryNode(
            ExpressionNode left,
            TokenType op,
            ExpressionNode right,
            int line)
            : base(line)
        {
            Left = left;
            Operator = op;
            Right = right;
        }
    }

    // Вызов функции: print(x), range(10).
    public sealed class CallNode : ExpressionNode
    {
        public ExpressionNode Callee { get; private set; }

        public List<ExpressionNode> Arguments { get; private set; }

        public CallNode(
            ExpressionNode callee,
            List<ExpressionNode> arguments,
            int line)
            : base(line)
        {
            Callee = callee;
            Arguments = arguments;
        }
    }

    // Список: [1, 2, 3].
    public sealed class ListNode : ExpressionNode
    {
        public List<ExpressionNode> Elements { get; private set; }

        public ListNode(
            List<ExpressionNode> elements,
            int line)
            : base(line)
        {
            Elements = elements;
        }
    }

    // Словарь: {"name": "Alex"}.
    public sealed class DictionaryNode : ExpressionNode
    {
        public List<ExpressionNode> Keys { get; private set; }

        public List<ExpressionNode> Values { get; private set; }

        public DictionaryNode(
            List<ExpressionNode> keys,
            List<ExpressionNode> values,
            int line)
            : base(line)
        {
            Keys = keys;
            Values = values;
        }
    }

    // Доступ к члену объекта: unit.move, unit.get_x.
    public sealed class MemberAccessNode : ExpressionNode
    {
        public ExpressionNode Target { get; private set; }
        public string MemberName { get; private set; }

        public MemberAccessNode(ExpressionNode target, string memberName, int line)
            : base(line)
        {
            Target = target;
            MemberName = memberName;
        }
    }

    // Индексация: list[0], dictionary["key"].
    public sealed class IndexNode : ExpressionNode
    {
        public ExpressionNode Target { get; private set; }

        public ExpressionNode Index { get; private set; }

        public IndexNode(
            ExpressionNode target,
            ExpressionNode index,
            int line)
            : base(line)
        {
            Target = target;
            Index = index;
        }
    }
}