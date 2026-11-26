using System.Net;

namespace TaskManagerApi.Exceptions;

public class UnauthorizedException : Exception, IHasHttpStatus
{
    private const string DefaultMessage = "Authentication is required to access this resource.";

    public UnauthorizedException() : base(DefaultMessage)
    {
    }

    public UnauthorizedException(string message) : base(message)
    {
    }

    public UnauthorizedException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public HttpStatusCode StatusCode => HttpStatusCode.Unauthorized;
}
