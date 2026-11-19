using System.Collections;

namespace GothicOnline;

// Preserve the identity reported to all subscribers even if an earlier handler
// queries an already removed native object or synchronously creates a new one.
internal sealed class LifecycleSnapshots<T> where T : Character
{
    private readonly Dictionary<int, Stack<T>> scopes = [];
    internal void Push(int id, T entity)
    {
        if (!scopes.TryGetValue(id, out var stack)) scopes.Add(id, stack = new Stack<T>());
        stack.Push(entity);
    }
    internal T? Peek(int id) => scopes.TryGetValue(id, out var stack) ? stack.Peek() : null;
    internal T? Pop(int id)
    {
        if (!scopes.TryGetValue(id, out var stack)) return null;
        T entity = stack.Pop();
        if (stack.Count == 0) scopes.Remove(id);
        return entity;
    }
}
