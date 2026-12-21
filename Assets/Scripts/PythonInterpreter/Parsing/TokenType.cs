namespace PythonInterpreter
{
    public enum TokenType
    {
        // Специальные токены
        EndOfFile,
        NewLine,
        Indent,
        Dedent,

        // Идентификаторы и литералы
        Identifier,
        Number,
        String,

        // Ключевые слова
        If,
        Elif,
        Else,
        While,
        For,
        In,
        Def,
        Return,
        Pass,
        And,
        Or,
        Not,
        True,
        False,
        None,

        // Арифметические операторы
        Plus,
        Minus,
        Multiply,
        Divide,
        FloorDivide,
        Modulo,
        Power,

        // Операторы сравнения
        Equal,
        NotEqual,
        Less,
        LessEqual,
        Greater,
        GreaterEqual,

        // Присваивание
        Assign,

        // Разделители
        LeftParen,
        RightParen,
        LeftBracket,
        RightBracket,
        LeftBrace,
        RightBrace,

        Comma,
        Colon,
        Dot
    }
}