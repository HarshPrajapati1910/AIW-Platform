namespace AIW.Application.Interfaces;

public interface ICurrentUserContext
{
    Guid UserId { get; }
    Guid? ActiveWorkspaceId { get; }
    string Role { get; }
    bool IsAuthenticated { get; }
}