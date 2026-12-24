namespace UnlamStudy.Domain.Exceptions;

/// <summary>
/// Se lanza cuando una operación no puede aplicarse porque el estado del recurso
/// cambió desde que se inició (por ejemplo, una propuesta sobre una versión vieja).
/// </summary>
public class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
