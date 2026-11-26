using System.Net;

namespace TaskManagerApi.Exceptions;

/// <summary>
/// Implemented by exceptions that map to an HTTP status, so GlobalExceptionHandler needs no per-exception mapping.
/// </summary>
public interface IHasHttpStatus
{
    HttpStatusCode StatusCode { get; }
}
