using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PythonInterpreter
{
    /// <summary>
    /// Выполняет AST, созданное существующими Lexer и Parser.
    /// Интерпретатор намеренно реализует ограниченное подмножество Python.
    /// </summary>
    public sealed class Interpreter
    {
        private readonly InterpreterOptions options;
        private readonly StringBuilder output = new StringBuilder();
        private EnvironmentFrame globals;
        private int steps;
        private int callDepth;

        public event Action<ExecutionEvent> ExecutionEventRaised;
        private readonly IGameAPI gameApi;
        private readonly ExecutionController executionController;

        public Interpreter() : this(new InterpreterOptions(), null) { }

        public Interpreter(InterpreterOptions options): this(options, null) { }

        public Interpreter(InterpreterOptions options, IGameAPI gameAPI)
            : this(options, gameAPI, null) { }

        public Interpreter(InterpreterOptions options, IGameAPI gameAPI, ExecutionController executionController)
        {
            this.options = options ?? new InterpreterOptions();
            this.gameApi = gameAPI;
            this.executionController = executionController;
        }

        public ExecutionResult Execute(ProgramNode program)
        {
            output.Length = 0;
            steps = 0;
            callDepth = 0;
            globals = new EnvironmentFrame(null);
            RegisterBuiltins(globals);

            if (program == null)
                return new ExecutionResult(false, "", "Программа не задана.", 0, null);

            try
            {
                ExecuteStatements(program.Statements, globals);
                RaiseEvent(ExecutionEventType.ExecutionFinished, 0, "Выполнение завершено.");
                return new ExecutionResult(true, output.ToString(), null, steps, globals.Snapshot());
            }
            catch (ReturnSignal)
            {
                return new ExecutionResult(false, output.ToString(),
                    "return нельзя использовать вне функции.", steps, globals.Snapshot());
            }
            catch (OperationCanceledException)
            {
                // Отмена должна дойти до PythonRunner, а не превращаться
                // в обычную ошибку выполнения интерпретатора.
                throw;
            }
            catch (InterpreterException ex)
            {
                RaiseEvent(ExecutionEventType.ExecutionFailed, ex.Line, ex.Message);
                return new ExecutionResult(false, output.ToString(), ex.Message, steps, globals.Snapshot());
            }
            catch (Exception ex)
            {
                string message = "Внутренняя ошибка интерпретатора: " + ex.Message;
                RaiseEvent(ExecutionEventType.ExecutionFailed, 0, message);
                return new ExecutionResult(false, output.ToString(), message, steps, globals.Snapshot());
            }
        }

        private void RegisterBuiltins(EnvironmentFrame env)
        {
            env.Define("print", new BuiltinFunction("print", Print));
            env.Define("range", new BuiltinFunction("range", Range));
            env.Define("len", new BuiltinFunction("len", Length));
            env.Define("str", new BuiltinFunction("str", ToStringValue));
            env.Define("int", new BuiltinFunction("int", ToInteger));
            env.Define("float", new BuiltinFunction("float", ToFloat));
            env.Define("bool", new BuiltinFunction("bool", ToBoolean));

            env.Define("get_unit", new BuiltinFunction("get_unit", GetUnit));
            env.Define("get_building", new BuiltinFunction("get_building", GetBuilding));
        }

        private void ExecuteStatements(List<StatementNode> statements, EnvironmentFrame env)
        {
            if (statements == null) return;

            for (int i = 0; i < statements.Count; i++)
                ExecuteStatement(statements[i], env);
        }

        private void ExecuteStatement(StatementNode statement, EnvironmentFrame env)
        {
            if (statement == null) return;
            Tick(statement.Line);
            RaiseEvent(ExecutionEventType.StatementStarted, statement.Line, statement.GetType().Name);

            AssignmentNode assignment = statement as AssignmentNode;
            if (assignment != null)
            {
                object value = Evaluate(assignment.Value, env);
                env.Define(assignment.Name, value);
                RaiseEvent(ExecutionEventType.VariableChanged, statement.Line, assignment.Name);
                return;
            }

            ExpressionStatementNode expressionStatement = statement as ExpressionStatementNode;
            if (expressionStatement != null)
            {
                Evaluate(expressionStatement.Expression, env);
                return;
            }

            IfNode ifNode = statement as IfNode;
            if (ifNode != null)
            {
                bool condition = IsTruthy(Evaluate(ifNode.Condition, env));
                RaiseEvent(ExecutionEventType.ConditionEvaluated, statement.Line, condition ? "true" : "false");
                ExecuteStatements(condition ? ifNode.ThenBranch : ifNode.ElseBranch, env);
                return;
            }

            WhileNode whileNode = statement as WhileNode;
            if (whileNode != null)
            {
                while (IsTruthy(Evaluate(whileNode.Condition, env)))
                {
                    RaiseEvent(ExecutionEventType.LoopIteration, statement.Line, "while");
                    ExecuteStatements(whileNode.Body, env);
                }
                return;
            }

            ForNode forNode = statement as ForNode;
            if (forNode != null)
            {
                IEnumerable<object> values = GetIterable(Evaluate(forNode.Iterable, env), statement.Line);
                int count = 0;
                foreach (object value in values)
                {
                    if (++count > options.MaxLoopIterations)
                        throw Error(statement.Line, "Превышен лимит итераций цикла.");
                    env.Define(forNode.VariableName, value);
                    RaiseEvent(ExecutionEventType.LoopIteration, statement.Line, forNode.VariableName);
                    ExecuteStatements(forNode.Body, env);
                }
                return;
            }

            FunctionDefinitionNode function = statement as FunctionDefinitionNode;
            if (function != null)
            {
                env.Define(function.Name, new UserFunction(function, env));
                return;
            }

            ReturnNode returnNode = statement as ReturnNode;
            if (returnNode != null)
                throw new ReturnSignal(returnNode.Value == null ? null : Evaluate(returnNode.Value, env));

            if (statement is PassNode)
                return;

            throw Error(statement.Line, "Неподдерживаемая инструкция: " + statement.GetType().Name);
        }

        private object Evaluate(ExpressionNode expression, EnvironmentFrame env)
        {
            if (expression == null) return null;
            Tick(expression.Line);

            LiteralNode literal = expression as LiteralNode;
            if (literal != null) return literal.Value;

            NameNode name = expression as NameNode;
            if (name != null)
            {
                object value;
                if (!env.TryGet(name.Name, out value))
                    throw Error(expression.Line, "Имя '" + name.Name + "' не определено.");
                return value;
            }

            ListNode list = expression as ListNode;
            if (list != null)
            {
                if (list.Elements.Count > options.MaxCollectionSize)
                    throw Error(expression.Line, "Список превышает допустимый размер.");
                List<object> values = new List<object>();
                for (int i = 0; i < list.Elements.Count; i++)
                    values.Add(Evaluate(list.Elements[i], env));
                return values;
            }

            DictionaryNode dictionary = expression as DictionaryNode;
            if (dictionary != null)
            {
                if (dictionary.Keys.Count > options.MaxCollectionSize)
                    throw Error(expression.Line, "Словарь превышает допустимый размер.");
                Dictionary<object, object> values = new Dictionary<object, object>();
                for (int i = 0; i < dictionary.Keys.Count; i++)
                {
                    object key = Evaluate(dictionary.Keys[i], env);
                    ValidateDictionaryKey(key, expression.Line);
                    values[key] = Evaluate(dictionary.Values[i], env);
                }
                return values;
            }

            UnaryNode unary = expression as UnaryNode;
            if (unary != null)
            {
                object value = Evaluate(unary.Operand, env);
                if (unary.Operator == TokenType.Not) return !IsTruthy(value);
                if (unary.Operator == TokenType.Minus) return -RequireNumber(value, expression.Line);
                if (unary.Operator == TokenType.Plus) return RequireNumber(value, expression.Line);
                throw Error(expression.Line, "Неизвестный унарный оператор.");
            }

            BinaryNode binary = expression as BinaryNode;
            if (binary != null) return EvaluateBinary(binary, env);

            IndexNode index = expression as IndexNode;
            if (index != null) return GetIndex(Evaluate(index.Target, env), Evaluate(index.Index, env), expression.Line);

            MemberAccessNode member = expression as MemberAccessNode;
            if (member != null)
                return GetMember(Evaluate(member.Target, env), member.MemberName, expression.Line);

            CallNode call = expression as CallNode;
            if (call != null)
            {
                object callee = Evaluate(call.Callee, env);
                List<object> args = new List<object>();
                for (int i = 0; i < call.Arguments.Count; i++)
                    args.Add(Evaluate(call.Arguments[i], env));
                return Call(callee, args, expression.Line);
            }

            throw Error(expression.Line, "Неподдерживаемое выражение: " + expression.GetType().Name);
        }

        private object EvaluateBinary(BinaryNode node, EnvironmentFrame env)
        {
            object left = Evaluate(node.Left, env);

            // and/or возвращают один из операндов, как в Python.
            if (node.Operator == TokenType.And)
                return IsTruthy(left) ? Evaluate(node.Right, env) : left;
            if (node.Operator == TokenType.Or)
                return IsTruthy(left) ? left : Evaluate(node.Right, env);

            object right = Evaluate(node.Right, env);
            double a, b;

            switch (node.Operator)
            {
                case TokenType.Plus:
                    if (left is string && right is string) return (string)left + (string)right;
                    if (left is List<object> && right is List<object>)
                    {
                        List<object> combined = new List<object>((List<object>)left);
                        combined.AddRange((List<object>)right);
                        if (combined.Count > options.MaxCollectionSize)
                            throw Error(node.Line, "Результат превышает допустимый размер списка.");
                        return combined;
                    }
                    return RequireNumber(left, node.Line) + RequireNumber(right, node.Line);
                case TokenType.Minus:
                    return RequireNumber(left, node.Line) - RequireNumber(right, node.Line);
                case TokenType.Multiply:
                    if (left is string && IsNumber(right))
                        return RepeatString((string)left, ToInt(right, node.Line), node.Line);
                    if (right is string && IsNumber(left))
                        return RepeatString((string)right, ToInt(left, node.Line), node.Line);
                    return RequireNumber(left, node.Line) * RequireNumber(right, node.Line);
                case TokenType.Divide:
                    a = RequireNumber(left, node.Line); b = RequireNumber(right, node.Line);
                    if (b == 0) throw Error(node.Line, "Деление на ноль.");
                    return a / b;
                case TokenType.FloorDivide:
                    a = RequireNumber(left, node.Line); b = RequireNumber(right, node.Line);
                    if (b == 0) throw Error(node.Line, "Деление на ноль.");
                    return Math.Floor(a / b);
                case TokenType.Modulo:
                    a = RequireNumber(left, node.Line); b = RequireNumber(right, node.Line);
                    if (b == 0) throw Error(node.Line, "Деление на ноль.");
                    return a % b;
                case TokenType.Power:
                    return Math.Pow(RequireNumber(left, node.Line), RequireNumber(right, node.Line));
                case TokenType.Equal: return ValuesEqual(left, right);
                case TokenType.NotEqual: return !ValuesEqual(left, right);
                case TokenType.Less: return Compare(left, right, node.Line) < 0;
                case TokenType.LessEqual: return Compare(left, right, node.Line) <= 0;
                case TokenType.Greater: return Compare(left, right, node.Line) > 0;
                case TokenType.GreaterEqual: return Compare(left, right, node.Line) >= 0;
                default: throw Error(node.Line, "Неизвестный бинарный оператор.");
            }
        }

        private object Call(object callee, List<object> args, int line)
        {
            BuiltinFunction builtin = callee as BuiltinFunction;
            if (builtin != null) return builtin.Invoke(args, line);

            BoundMethod method = callee as BoundMethod;
            if (method != null) return method.Invoke(args, line);

            UserFunction function = callee as UserFunction;
            if (function == null) throw Error(line, "Объект не является функцией.");
            if (args.Count != function.Definition.Parameters.Count)
                throw Error(line, "Функция '" + function.Definition.Name + "' ожидает " +
                    function.Definition.Parameters.Count + " арг., получено " + args.Count + ".");
            if (++callDepth > options.MaxCallDepth)
            {
                callDepth--;
                throw Error(line, "Превышена максимальная глубина вызовов функций.");
            }

            try
            {
                EnvironmentFrame local = new EnvironmentFrame(function.Closure);
                for (int i = 0; i < args.Count; i++)
                    local.Define(function.Definition.Parameters[i], args[i]);
                try
                {
                    ExecuteStatements(function.Definition.Body, local);
                }
                catch (ReturnSignal signal)
                {
                    return signal.Value;
                }
                return null;
            }
            finally { callDepth--; }
        }

        private object Print(List<object> args, int line)
        {
            string separator = " ";
            string ending = "\n";
            for (int i = 0; i < args.Count; i++)
            {
                if (i > 0) output.Append(separator);
                output.Append(FormatValue(args[i]));
            }
            output.Append(ending);
            RaiseEvent(ExecutionEventType.OutputWritten, line, output.ToString());
            return null;
        }

        private object Range(List<object> args, int line)
        {
            if (args.Count < 1 || args.Count > 3)
                throw Error(line, "range() принимает от одного до трёх аргументов.");
            int start = 0, stop, step = 1;
            if (args.Count == 1) stop = ToInt(args[0], line);
            else { start = ToInt(args[0], line); stop = ToInt(args[1], line); }
            if (args.Count == 3) step = ToInt(args[2], line);
            if (step == 0) throw Error(line, "Аргумент шага range() не может быть равен нулю.");
            long length = step > 0
                ? (stop <= start ? 0 : ((long)stop - start + step - 1) / step)
                : (stop >= start ? 0 : ((long)start - stop - step - 1) / -(long)step);
            if (length > options.MaxLoopIterations)
                throw Error(line, "range() превышает лимит элементов.");
            return new PyRange(start, stop, step);
        }

        private object Length(List<object> args, int line)
        {
            RequireArgumentCount("len", args, 1, line);
            if (args[0] is string) return (double)((string)args[0]).Length;
            if (args[0] is List<object>) return (double)((List<object>)args[0]).Count;
            if (args[0] is Dictionary<object, object>) return (double)((Dictionary<object, object>)args[0]).Count;
            PyRange range = args[0] as PyRange;
            if (range != null) return (double)range.Count;
            throw Error(line, "len() ожидает строку, список, словарь или range.");
        }

        private object ToStringValue(List<object> args, int line)
        {
            RequireArgumentCount("str", args, 1, line);
            return FormatValue(args[0]);
        }

        private object ToInteger(List<object> args, int line)
        {
            RequireArgumentCount("int", args, 1, line);
            if (args[0] is bool) return (bool)args[0] ? 1.0 : 0.0;
            if (args[0] is string)
            {
                double parsed;
                if (double.TryParse((string)args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                    return Math.Truncate(parsed);
                throw Error(line, "Невозможно преобразовать строку в int.");
            }
            return Math.Truncate(RequireNumber(args[0], line));
        }

        private object ToFloat(List<object> args, int line)
        {
            RequireArgumentCount("float", args, 1, line);
            if (args[0] is string)
            {
                double parsed;
                if (double.TryParse((string)args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                    return parsed;
                throw Error(line, "Невозможно преобразовать строку в float.");
            }
            return RequireNumber(args[0], line);
        }

        private object ToBoolean(List<object> args, int line)
        {
            RequireArgumentCount("bool", args, 1, line);
            return IsTruthy(args[0]);
        }

        private void RequireArgumentCount(string name, List<object> args, int count, int line)
        {
            if (args.Count != count) throw Error(line, name + "() ожидает " + count + " арг.");
        }

        private IEnumerable<object> GetIterable(object value, int line)
        {
            List<object> list = value as List<object>;
            if (list != null) return list;
            string text = value as string;
            if (text != null)
            {
                List<object> chars = new List<object>();
                for (int i = 0; i < text.Length; i++) chars.Add(text[i].ToString());
                return chars;
            }
            PyRange range = value as PyRange;
            if (range != null) return range;
            throw Error(line, "Объект не является итерируемым.");
        }

        private object GetIndex(object target, object index, int line)
        {
            string text = target as string;
            if (text != null)
            {
                int i = NormalizeIndex(ToInt(index, line), text.Length, line);
                return text[i].ToString();
            }
            List<object> list = target as List<object>;
            if (list != null) return list[NormalizeIndex(ToInt(index, line), list.Count, line)];
            Dictionary<object, object> dictionary = target as Dictionary<object, object>;
            if (dictionary != null)
            {
                ValidateDictionaryKey(index, line);
                object value;
                if (!dictionary.TryGetValue(index, out value))
                    throw Error(line, "Ключ отсутствует в словаре.");
                return value;
            }
            throw Error(line, "Индексация поддерживается только для строк, списков и словарей.");
        }

        private int NormalizeIndex(int index, int count, int line)
        {
            if (index < 0) index += count;
            if (index < 0 || index >= count) throw Error(line, "Индекс выходит за границы последовательности.");
            return index;
        }

        private void ValidateDictionaryKey(object key, int line)
        {
            if (!(key == null || key is string || key is bool || IsNumber(key)))
                throw Error(line, "Ключом словаря может быть только число, строка, bool или None.");
        }

        private string RepeatString(string value, int count, int line)
        {
            if (count < 0) count = 0;
            if ((long)value.Length * count > options.MaxStringLength)
                throw Error(line, "Результат повторения строки слишком велик.");
            StringBuilder builder = new StringBuilder(value.Length * count);
            for (int i = 0; i < count; i++) builder.Append(value);
            return builder.ToString();
        }

        private int Compare(object left, object right, int line)
        {
            if (IsNumber(left) && IsNumber(right))
                return RequireNumber(left, line).CompareTo(RequireNumber(right, line));
            if (left is string && right is string)
                return string.CompareOrdinal((string)left, (string)right);
            throw Error(line, "Операторы сравнения требуют два числа или две строки.");
        }

        private bool ValuesEqual(object left, object right)
        {
            if (left == null || right == null) return left == right;
            if (IsNumber(left) && IsNumber(right))
                return Convert.ToDouble(left, CultureInfo.InvariantCulture) ==
                       Convert.ToDouble(right, CultureInfo.InvariantCulture);
            if (left is bool && right is bool) return (bool)left == (bool)right;
            if (left is string && right is string) return (string)left == (string)right;
            return object.ReferenceEquals(left, right);
        }

        private bool IsTruthy(object value)
        {
            if (value == null) return false;
            if (value is bool) return (bool)value;
            if (IsNumber(value)) return Convert.ToDouble(value, CultureInfo.InvariantCulture) != 0;
            if (value is string) return ((string)value).Length > 0;
            if (value is List<object>) return ((List<object>)value).Count > 0;
            if (value is Dictionary<object, object>) return ((Dictionary<object, object>)value).Count > 0;
            PyRange range = value as PyRange;
            if (range != null) return range.Count > 0;
            return true;
        }

        private bool IsNumber(object value)
        {
            return value is double || value is float || value is int || value is long;
        }

        private double RequireNumber(object value, int line)
        {
            if (!IsNumber(value)) throw Error(line, "Ожидалось числовое значение.");
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }

        private int ToInt(object value, int line)
        {
            double number = RequireNumber(value, line);
            if (number != Math.Truncate(number) || number > int.MaxValue || number < int.MinValue)
                throw Error(line, "Ожидалось целое число в допустимом диапазоне.");
            return (int)number;
        }

        private string FormatValue(object value)
        {
            if (value == null) return "None";
            if (value is bool) return (bool)value ? "True" : "False";
            if (IsNumber(value)) return Convert.ToString(value, CultureInfo.InvariantCulture);
            if (value is string) return (string)value;
            List<object> list = value as List<object>;
            if (list != null)
            {
                StringBuilder b = new StringBuilder("[");
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) b.Append(", ");
                    b.Append(FormatRepr(list[i]));
                }
                return b.Append("]").ToString();
            }
            Dictionary<object, object> dict = value as Dictionary<object, object>;
            if (dict != null)
            {
                StringBuilder b = new StringBuilder("{");
                bool first = true;
                foreach (KeyValuePair<object, object> pair in dict)
                {
                    if (!first) b.Append(", ");
                    first = false;
                    b.Append(FormatRepr(pair.Key)).Append(": ").Append(FormatRepr(pair.Value));
                }
                return b.Append("}").ToString();
            }
            PyRange range = value as PyRange;
            if (range != null) return "range(" + range.Start + ", " + range.Stop + ", " + range.Step + ")";
            if (value is PyUnit) return "<Unit>";
            if (value is BoundMethod) return value.ToString();
            return "<object>";
        }

        private object GetUnit(List<object> args, int line)
        {
            RequireArgumentCount("get_unit", args, 1, line);
            if (gameApi == null)
                throw Error(line, "Игровое API не подключено.");
            if (!(args[0] is string))
                throw Error(line, "Аргумент get_unit() должен быть строковым идентификатором.");

            try
            {
                IGameUnit unit = gameApi.GetUnit((string)args[0]);
                if (unit == null)
                    throw Error(line, "Игровое API вернуло пустой объект юнита.");
                return new PyUnit(unit);
            }
            catch (InterpreterException) { throw; }
            catch (Exception ex) { throw Error(line, ex.Message); }
        }

        private object GetBuilding(List<object> args, int line)
        {
            RequireArgumentCount("get_building", args, 1, line);
            if (gameApi == null)
                throw Error(line, "Игровое API не подключено.");
            if (!(args[0] is string))
                throw Error(line, "Аргумент get_building() должен быть строковым идентификатором.");

            try
            {
                IGameBuilding building = gameApi.GetBuilding((string)args[0]);
                if (building == null)
                    throw Error(line, "Игровое API вернуло пустой объект здания.");
                return new PyBuilding(building);
            }
            catch (InterpreterException) { throw; }
            catch (Exception ex) { throw Error(line, ex.Message); }
        }

        private object GetMember(object target, string memberName, int line)
        {
            // Методы встроенного типа list.
            List<object> list = target as List<object>;
            if (list != null)
            {
                switch (memberName)
                {
                    case "append":
                        return new BoundMethod("append", delegate(List<object> args, int callLine)
                        {
                            RequireArgumentCount("append", args, 1, callLine);
                            if (list.Count >= options.MaxCollectionSize)
                                throw Error(callLine, "Превышен максимальный размер списка.");
                            list.Add(args[0]);
                            return null;
                        });
                    case "remove":
                        return new BoundMethod("remove", delegate(List<object> args, int callLine)
                        {
                            RequireArgumentCount("remove", args, 1, callLine);
                            for (int i = 0; i < list.Count; i++)
                            {
                                if (ValuesEqual(list[i], args[0]))
                                {
                                    list.RemoveAt(i);
                                    return null;
                                }
                            }
                            throw Error(callLine, "Элемент для удаления отсутствует в списке.");
                        });
                    case "pop":
                        return new BoundMethod("pop", delegate(List<object> args, int callLine)
                        {
                            if (args.Count > 1)
                                throw Error(callLine, "pop() ожидает не более одного аргумента.");
                            if (list.Count == 0)
                                throw Error(callLine, "Нельзя удалить элемент из пустого списка.");
                            int index = args.Count == 0
                                ? list.Count - 1
                                : NormalizeIndex(ToInt(args[0], callLine), list.Count, callLine);
                            object value = list[index];
                            list.RemoveAt(index);
                            return value;
                        });
                    case "clear":
                        return new BoundMethod("clear", delegate(List<object> args, int callLine)
                        {
                            RequireArgumentCount("clear", args, 0, callLine);
                            list.Clear();
                            return null;
                        });
                    default:
                        throw Error(line, "У списка нет метода '" + memberName + "'.");
                }
            }

            PyBuilding building = target as PyBuilding;
            if (building != null)
            {
                if (memberName == "get_coordinates")
                {
                    return new BoundMethod("get_coordinates", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("get_coordinates", args, 0, callLine);
                        List<double> coordinates = building.GameBuilding.GetCoordinates();
                        if (coordinates == null || coordinates.Count != 2)
                            throw Error(callLine, "Здание должно возвращать ровно две координаты.");
                        return new List<object> { coordinates[0], coordinates[1] };
                    });
                }

                throw Error(line, "У здания нет метода '" + memberName + "'.");
            }

            PyUnit unit = target as PyUnit;
            if (unit == null)
                throw Error(line, "Обращение к членам поддерживается только для игровых объектов.");

            switch (memberName)
            {
                case "move":
                    return new BoundMethod("move", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("move", args, 2, callLine);
                        if (!(args[0] is string))
                            throw Error(callLine, "Первый аргумент move() должен быть строкой.");
                        int distance = ToInt(args[1], callLine);
                        if (distance < 0)
                            throw Error(callLine, "Расстояние не может быть отрицательным.");
                        unit.GameUnit.Move((string)args[0], distance);
                        return null;
                    });
                case "get_x":
                    return new BoundMethod("get_x", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("get_x", args, 0, callLine);
                        return unit.GameUnit.GetX();
                    });
                case "get_y":
                    return new BoundMethod("get_y", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("get_y", args, 0, callLine);
                        return unit.GameUnit.GetY();
                    });
                case "mine":
                    return new BoundMethod("mine", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("mine", args, 0, callLine);
                        try { return (double)unit.GameUnit.Mine(); }
                        catch (Exception ex) { throw Error(callLine, ex.Message); }
                    });
                case "unload":
                    return new BoundMethod("unload", delegate(List<object> args, int callLine)
                    {
                        RequireArgumentCount("unload", args, 0, callLine);
                        try { return (double)unit.GameUnit.Unload(); }
                        catch (Exception ex) { throw Error(callLine, ex.Message); }
                    });
                default:
                    throw Error(line, "У игрового объекта нет метода '" + memberName + "'.");
            }
        }

        private string FormatRepr(object value)
        {
            if (value is string) return "'" + ((string)value).Replace("\\", "\\\\").Replace("'", "\\'") + "'";
            return FormatValue(value);
        }

        private void Tick(int line)
        {
            executionController?.Checkpoint();

            steps++;
            if (steps > options.MaxSteps)
                throw Error(line, "Превышен лимит операций интерпретатора.");
        }

        private void RaiseEvent(ExecutionEventType type, int line, string detail)
        {
            Action<ExecutionEvent> handler = ExecutionEventRaised;
            if (handler != null) handler(new ExecutionEvent(type, line, detail));
        }

        private InterpreterException Error(int line, string message)
        {
            return new InterpreterException(message, line);
        }

        private sealed class ReturnSignal : Exception
        {
            public object Value;
            public ReturnSignal(object value) { Value = value; }
        }

        private sealed class BuiltinFunction
        {
            private readonly string name;
            private readonly Func<List<object>, int, object> callback;
            public BuiltinFunction(string name, Func<List<object>, int, object> callback)
            { this.name = name; this.callback = callback; }
            public object Invoke(List<object> args, int line) { return callback(args, line); }
            public override string ToString() { return "<built-in function " + name + ">"; }
        }

        private sealed class BoundMethod
        {
            private readonly string name;
            private readonly Func<List<object>, int, object> callback;
            public BoundMethod(string name, Func<List<object>, int, object> callback)
            {
                this.name = name;
                this.callback = callback;
            }
            public object Invoke(List<object> args, int line) { return callback(args, line); }
            public override string ToString() { return "<bound method " + name + ">"; }
        }

        private sealed class PyBuilding
        {
            public IGameBuilding GameBuilding { get; private set; }
            public PyBuilding(IGameBuilding building) { GameBuilding = building; }
            public override string ToString() { return "<Building>"; }
        }

        private sealed class PyUnit
        {
            public IGameUnit GameUnit { get; private set; }
            public PyUnit(IGameUnit gameUnit) { GameUnit = gameUnit; }
            public override string ToString() { return "<Unit>"; }
        }

        private sealed class UserFunction
        {
            public FunctionDefinitionNode Definition;
            public EnvironmentFrame Closure;
            public UserFunction(FunctionDefinitionNode definition, EnvironmentFrame closure)
            { Definition = definition; Closure = closure; }
        }

        private sealed class EnvironmentFrame
        {
            private readonly Dictionary<string, object> values = new Dictionary<string, object>();
            private readonly EnvironmentFrame parent;
            public EnvironmentFrame(EnvironmentFrame parent) { this.parent = parent; }
            public void Define(string name, object value) { values[name] = value; }
            public bool TryGet(string name, out object value)
            {
                if (values.TryGetValue(name, out value)) return true;
                if (parent != null) return parent.TryGet(name, out value);
                value = null;
                return false;
            }
            public Dictionary<string, object> Snapshot()
            {
                Dictionary<string, object> copy = parent == null
                    ? new Dictionary<string, object>()
                    : parent.Snapshot();
                foreach (KeyValuePair<string, object> pair in values)
                    if (!(pair.Value is BuiltinFunction) && !(pair.Value is UserFunction))
                        copy[pair.Key] = pair.Value;
                return copy;
            }
        }

        private sealed class PyRange : IEnumerable<object>
        {
            public readonly int Start, Stop, Step;
            public readonly long Count;
            public PyRange(int start, int stop, int step)
            {
                Start = start; Stop = stop; Step = step;
                Count = step > 0
                    ? (stop <= start ? 0 : ((long)stop - start + step - 1) / step)
                    : (stop >= start ? 0 : ((long)start - stop - step - 1) / -(long)step);
            }
            public IEnumerator<object> GetEnumerator()
            {
                for (long i = 0, value = Start; i < Count; i++, value += Step)
                    yield return (double)value;
            }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
            { return GetEnumerator(); }
        }
    }

    public sealed class InterpreterOptions
    {
        public int MaxSteps = 100000;
        public int MaxLoopIterations = 10000;
        public int MaxCallDepth = 64;
        public int MaxCollectionSize = 10000;
        public int MaxStringLength = 100000;
    }

    public sealed class ExecutionResult
    {
        public bool Success { get; private set; }
        public string Output { get; private set; }
        public string Error { get; private set; }
        public int Steps { get; private set; }
        public Dictionary<string, object> Variables { get; private set; }

        public ExecutionResult(bool success, string output, string error, int steps,
            Dictionary<string, object> variables)
        {
            Success = success; Output = output; Error = error; Steps = steps;
            Variables = variables ?? new Dictionary<string, object>();
        }
    }

    public sealed class InterpreterException : Exception
    {
        public int Line { get; private set; }
        public InterpreterException(string message, int line)
            : base("Ошибка выполнения" + (line > 0 ? " (строка " + line + ")" : "") + ": " + message)
        { Line = line; }
    }

    public enum ExecutionEventType
    {
        StatementStarted,
        VariableChanged,
        ConditionEvaluated,
        LoopIteration,
        OutputWritten,
        ExecutionFinished,
        ExecutionFailed
    }

    public sealed class ExecutionEvent
    {
        public ExecutionEventType Type { get; private set; }
        public int Line { get; private set; }
        public string Detail { get; private set; }
        public ExecutionEvent(ExecutionEventType type, int line, string detail)
        { Type = type; Line = line; Detail = detail; }
    }
}