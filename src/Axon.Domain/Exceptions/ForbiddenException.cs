namespace Axon.Domain.Exceptions;

// Falta de permiso detectada en la capa de aplicación (cuando el permiso
// requerido depende de datos de la petición y no se puede fijar con el atributo
// estático RequirePermission). El middleware la mapea a 403 con code FORBIDDEN,
// igual que el atributo.
public class ForbiddenException : Exception
{
    public ForbiddenException(string message)
        : base(message)
    {
    }
}
