namespace TaskFlow.Api.Services;

public class NotFoundException : Exception
{
    public NotFoundException(string entity, int id) : base($"{entity} with id {id} was not found.") { }
}

public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}
