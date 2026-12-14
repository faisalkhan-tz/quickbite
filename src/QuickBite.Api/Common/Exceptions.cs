namespace QuickBite.Api.Common;

/// <summary>The restaurant, dish, customer or order asked for does not exist. Maps to 404.</summary>
public sealed class NotFoundException(string resource, object id)
    : Exception($"{resource} {id} was not found.");

/// <summary>The request clashes with the resource's current state (duplicate, illegal status change). Maps to 409.</summary>
public sealed class ConflictException(string message) : Exception(message);

/// <summary>The request is well formed but a business rule blocks it. Maps to 422.</summary>
public sealed class BusinessRuleException(string message, IDictionary<string, object?>? extensions = null)
    : Exception(message)
{
    /// <summary>Extra machine-readable details copied into the problem response (e.g. problemDishIds).</summary>
    public IReadOnlyDictionary<string, object?> Extensions { get; } =
        new Dictionary<string, object?>(extensions ?? new Dictionary<string, object?>());
}
