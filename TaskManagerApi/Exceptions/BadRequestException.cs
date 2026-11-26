using System.Net;

namespace TaskManagerApi.Exceptions;

public class BadRequestException : Exception, IHasHttpStatus
{
    private const string DefaultMessage = "The request is invalid.";

    public BadRequestException() : base(DefaultMessage)
    {
    }

    public BadRequestException(string message) : base(message)
    {
    }

    public BadRequestException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public HttpStatusCode StatusCode => HttpStatusCode.BadRequest;
}
