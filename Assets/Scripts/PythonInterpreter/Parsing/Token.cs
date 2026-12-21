using System;

namespace PythonInterpreter
{
    public sealed class Token
    {
        public TokenType Type { get; private set; }

        public string Lexeme { get; private set; }

        public object Value { get; private set; }

        public int Line { get; private set; }

        public int Column { get; private set; }

        public Token(
            TokenType type,
            string lexeme,
            object value,
            int line,
            int column)
        {
            Type = type;
            Lexeme = lexeme;
            Value = value;
            Line = line;
            Column = column;
        }

        public override string ToString()
        {
            return string.Format(
                "{0} '{1}' ({2}:{3})",
                Type,
                Lexeme,
                Line,
                Column
            );
        }
    }
}