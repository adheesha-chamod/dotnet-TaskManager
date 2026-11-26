using System.Net;

namespace TaskManagerApi.Exceptions;

public class NotFoundException : Exception, IHasHttpStatus
{
    private const string DefaultMessage = "The requested resource was not found.";

    public NotFoundException() : base(DefaultMessage)
    {
    }

    public NotFoundException(string message) : base(message)
    {
    }

    public NotFoundException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public HttpStatusCode StatusCode => HttpStatusCode.NotFound;
}
