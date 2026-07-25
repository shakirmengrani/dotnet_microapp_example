using System;
using System.Collections.Concurrent;

namespace brokerage.Contract;

public static class ServiceTypeRegistry
{
    private static readonly ConcurrentDictionary<string, Type> _registeredTypes = new();

    // Modules call this on boot to map a friendly string alias to their type
    public static void Register(string serviceAlias, Type serviceType)
    {
        _registeredTypes[serviceAlias] = serviceType;
    }

    // The Orders module uses this to look up types safely without magic strings
    public static Type Get(string serviceAlias)
    {
        if (!_registeredTypes.TryGetValue(serviceAlias, out var type))
        {
            throw new InvalidOperationException($"The dynamic service alias '{serviceAlias}' was not registered by any loaded module.");
        }
        return type;
    }
}