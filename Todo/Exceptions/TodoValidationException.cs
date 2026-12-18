namespace Todo.Exceptions;

public sealed class TodoValidationException(string message, string parameterName)
    : ArgumentException(message, parameterName)
{
}
