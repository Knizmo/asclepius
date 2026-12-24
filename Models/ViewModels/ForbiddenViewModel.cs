namespace Asclepius.Models.ViewModels;

public sealed class ForbiddenViewModel
{
    public required string Message { get; init; }
    public string? Detail { get; init; }
}
