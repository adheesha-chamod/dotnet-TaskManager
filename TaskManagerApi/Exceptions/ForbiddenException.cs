using System.Net;

namespace TaskManagerApi.Exceptions;

public class ForbiddenException : Exception, IHasHttpStatus
{
    private const string DefaultMessage = "You do not have permission to access this resource.";

    public ForbiddenException() : base(DefaultMessage)
    {
    }

    public ForbiddenException(string message) : base(message)
    {
    }

    public ForbiddenException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public HttpStatusCode StatusCode => HttpStatusCode.Forbidden;
}
