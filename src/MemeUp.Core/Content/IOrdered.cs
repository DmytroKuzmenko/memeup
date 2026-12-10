namespace MemeUp.Core.Content;

/// <summary>Content a Curator can reorder among its siblings.</summary>
public interface IOrdered
{
    Guid Id { get; }
    int OrderIndex { get; set; }
}
