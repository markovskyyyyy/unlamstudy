namespace UnlamStudy.Domain.Exceptions;

/// <summary>
/// Se lanza cuando un usuario autenticado intenta acceder o modificar un recurso
/// para el cual no tiene permisos (por ejemplo, el progreso privado de alguien que
/// no es amigo aceptado).
/// </summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message)
        : base(message)
    {
    }
}
