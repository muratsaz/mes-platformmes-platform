using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Serilog.Core;
using Serilog.Events;

namespace MesPlatform.API.Logging;

public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private const string RedactedValue = "***REDACTED***";

    private static readonly string[] SensitiveKeywords =
    [
        "Password",
        "PasswordHash",
        "AccessToken",
        "RefreshToken",
        "SecretKey",
        "ApiKey"
    ];

    [ThreadStatic]
    private static HashSet<object>? _visited;

    public bool TryDestructure(
        object value,
        ILogEventPropertyValueFactory propertyValueFactory,
        [NotNullWhen(true)] out LogEventPropertyValue? result)
    {
        var type = value.GetType();

        if (type.IsPrimitive
            || value is string
            || value is DateTime
            || value is DateTimeOffset
            || value is DateOnly
            || value is TimeOnly
            || value is Guid
            || value is decimal
            || value is IEnumerable)
        {
            result = null;
            return false;
        }

        var properties = type
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

        if (!properties.Any(p => IsSensitiveProperty(p.Name)))
        {
            result = null;
            return false;
        }

        _visited ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (!_visited.Add(value))
        {
            result = new ScalarValue($"[Cyclic:{type.Name}]");
            return true;
        }

        try
        {
            var logProperties = new List<LogEventProperty>(properties.Length);

            foreach (var prop in properties)
            {
                if (IsSensitiveProperty(prop.Name))
                {
                    logProperties.Add(new LogEventProperty(prop.Name, new ScalarValue(RedactedValue)));
                    continue;
                }

                object? propValue;
                try
                {
                    propValue = prop.GetValue(value);
                }
                catch
                {
                    propValue = "[Unavailable]";
                }

                var propertyValue = propertyValueFactory.CreatePropertyValue(propValue, destructureObjects: true);
                logProperties.Add(new LogEventProperty(prop.Name, propertyValue));
            }

            result = new StructureValue(logProperties, type.Name);
            return true;
        }
        finally
        {
            _visited.Remove(value);
        }
    }

    private static bool IsSensitiveProperty(string propertyName)
    {
        foreach (var keyword in SensitiveKeywords)
        {
            if (propertyName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
