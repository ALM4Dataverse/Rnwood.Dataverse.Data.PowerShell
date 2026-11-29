using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
    internal static class DataverseSdkObjectConverter
    {
        public static Type ResolveType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                throw new ArgumentException("A Dataverse SDK type name is required.", nameof(typeName));
            }

            var assemblies = new List<Assembly>
            {
                typeof(Entity).Assembly,
                typeof(ServiceClient).Assembly
            };
            try
            {
                assemblies.Add(Assembly.Load(new AssemblyName("Microsoft.Crm.Sdk.Proxy")));
            }
            catch (FileNotFoundException)
            {
                // The proxy assembly is optional for core SDK types.
            }

            var type = assemblies.Select(assembly => assembly.GetType(typeName, false, false))
                .FirstOrDefault(candidate => candidate != null);
            if (type == null && typeName.IndexOf(",", StringComparison.Ordinal) >= 0)
            {
                var qualifiedType = Type.GetType(typeName, false, false);
                if (qualifiedType?.Assembly == typeof(Entity).Assembly ||
                    qualifiedType?.Assembly == typeof(ServiceClient).Assembly)
                {
                    type = qualifiedType;
                }
            }

            if (type == null)
            {
                throw new ArgumentException(
                    $"The Dataverse SDK type '{typeName}' is not available in the module's isolated SDK assemblies.",
                    nameof(typeName));
            }

            return type;
        }

        public static object Convert(object value, Type targetType)
        {
            if (value == null)
            {
                return null;
            }

            if (value is System.Management.Automation.PSObject psObject)
            {
                value = psObject.BaseObject;
            }

            if (targetType.IsInstanceOfType(value))
            {
                return value;
            }

            if (targetType == typeof(object))
            {
                return value;
            }

            var nullableType = Nullable.GetUnderlyingType(targetType);
            if (nullableType != null)
            {
                return Convert(value, nullableType);
            }

            if (targetType.IsEnum)
            {
                return value is string text
                    ? Enum.Parse(targetType, text, true)
                    : Enum.ToObject(targetType, value);
            }

            if (targetType == typeof(Guid))
            {
                return value is Guid guid ? guid : Guid.Parse(value.ToString());
            }

            if (targetType == typeof(Uri))
            {
                return value is Uri uri ? uri : new Uri(value.ToString(), UriKind.RelativeOrAbsolute);
            }

            if (targetType == typeof(string) || targetType.IsPrimitive || targetType == typeof(decimal))
            {
                return System.Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
            }

            if (targetType.IsArray && value is IEnumerable arrayValues)
            {
                var elementType = targetType.GetElementType();
                var converted = arrayValues.Cast<object>().Select(item => Convert(item, elementType)).ToArray();
                var result = Array.CreateInstance(elementType, converted.Length);
                for (var i = 0; i < converted.Length; i++)
                {
                    result.SetValue(converted[i], i);
                }
                return result;
            }

            if (IsDictionaryType(targetType) && TryGetDictionaryEntries(value, out var dictionaryEntries))
            {
                return CreateDictionary(targetType, dictionaryEntries);
            }

            if (targetType == typeof(ServiceClient))
            {
                return ConvertConnection(value);
            }

            if (targetType == typeof(EntityReference))
            {
                var logicalName = ReadProperty(value, "LogicalName") as string;
                var id = (Guid)Convert(ReadProperty(value, "Id"), typeof(Guid));
                return new EntityReference(logicalName, id);
            }

            if (targetType == typeof(Entity))
            {
                var logicalName = ReadProperty(value, "LogicalName") as string;
                var entity = new Entity(logicalName);
                var id = ReadProperty(value, "Id");
                if (id != null)
                {
                    entity.Id = (Guid)Convert(id, typeof(Guid));
                }

                var attributes = ReadProperty(value, "Attributes");
                if (TryGetDictionaryEntries(attributes, out var attributeEntries))
                {
                    foreach (var entry in attributeEntries)
                    {
                        entity.Attributes[(string)entry.Key] = ConvertAttributeValue(entry.Value);
                    }
                }
                return entity;
            }

            if (targetType == typeof(OrganizationRequest))
            {
                var requestName = ReadProperty(value, "RequestName") as string;
                var request = new OrganizationRequest(requestName);
                var parameters = ReadProperty(value, "Parameters");
                if (TryGetDictionaryEntries(parameters, out var parameterEntries))
                {
                    foreach (var entry in parameterEntries)
                    {
                        request.Parameters[(string)entry.Key] = ConvertAttributeValue(entry.Value);
                    }
                }
                return request;
            }

            var knownSdkObject = MaterializeKnownSdkType(value, targetType);
            if (knownSdkObject != null)
            {
                return knownSdkObject;
            }

            return Materialize(value, targetType);
        }

        public static object Materialize(object source, Type targetType, IDictionary properties = null, object[] arguments = null)
        {
            if (source != null && targetType.IsInstanceOfType(source))
            {
                return source;
            }

            var constructorArguments = arguments ?? Array.Empty<object>();
            var constructors = targetType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            var constructor = constructors.FirstOrDefault(candidate =>
            {
                var parameters = candidate.GetParameters();
                return parameters.Length == constructorArguments.Length &&
                    parameters.Select((parameter, index) => CanConvert(constructorArguments[index], parameter.ParameterType)).All(x => x);
            });

            object result;
            if (constructor != null)
            {
                result = constructor.Invoke(constructor.GetParameters()
                    .Select((parameter, index) => Convert(constructorArguments[index], parameter.ParameterType))
                    .ToArray());
            }
            else if (targetType.GetConstructor(Type.EmptyTypes) != null)
            {
                result = Activator.CreateInstance(targetType);
            }
            else
            {
                throw new InvalidOperationException(
                    $"Could not find a usable public constructor for '{targetType.FullName}'. Supply -ArgumentList.");
            }

            if (source != null)
            {
                CopyProperties(source, result);
            }

            if (properties != null)
            {
                foreach (DictionaryEntry entry in properties)
                {
                    SetProperty(result, entry.Key.ToString(), entry.Value);
                }
            }

            return result;
        }

        private static bool CanConvert(object value, Type targetType)
        {
            try
            {
                Convert(value, targetType);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is FormatException ||
                                       ex is InvalidCastException || ex is InvalidOperationException ||
                                       ex is OverflowException)
            {
                return false;
            }
        }

        private static void CopyProperties(object source, object target)
        {
            foreach (var sourceProperty in source.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(property => property.CanRead && property.GetIndexParameters().Length == 0))
            {
                var targetProperty = target.GetType().GetProperty(
                    sourceProperty.Name, BindingFlags.Public | BindingFlags.Instance);
                if (targetProperty == null)
                {
                    continue;
                }

                try
                {
                    var sourceValue = sourceProperty.GetValue(source);
                    if (!targetProperty.CanWrite &&
                        !(TryGetDictionaryEntries(targetProperty.GetValue(target), out _) &&
                          TryGetDictionaryEntries(sourceValue, out _)))
                    {
                        continue;
                    }

                    SetProperty(target, targetProperty.Name, sourceValue);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidCastException ||
                                           ex is TargetInvocationException)
                {
                    throw new InvalidOperationException(
                        $"Could not convert property '{sourceProperty.Name}' from '{source.GetType().FullName}' to '{target.GetType().FullName}'.",
                        ex);
                }
            }
        }

        private static void SetProperty(object target, string name, object value)
        {
            var property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property == null)
            {
                throw new ArgumentException(
                    $"Property '{name}' does not exist on '{target.GetType().FullName}'.",
                    nameof(name));
            }

            if (!property.CanWrite)
            {
                var existingValue = property.GetValue(target);
                if (TryGetDictionaryEntries(existingValue, out _) &&
                    TryGetDictionaryEntries(value, out var entries))
                {
                    foreach (var entry in entries)
                    {
                        SetDictionaryEntry(existingValue, entry.Key, entry.Value, target.GetType().Assembly);
                    }
                    return;
                }

                throw new ArgumentException(
                    $"Property '{name}' is not writable on '{target.GetType().FullName}'.",
                    nameof(name));
            }

            property.SetValue(target, Convert(value, property.PropertyType));
        }

        private static object MaterializeKnownSdkType(object source, Type targetType)
        {
            var targetName = targetType.FullName;
            if (targetName == typeof(EntityReference).FullName)
            {
                return Activator.CreateInstance(
                    targetType,
                    ReadProperty(source, "LogicalName"),
                    Convert(ReadProperty(source, "Id"), typeof(Guid)));
            }

            if (targetName == typeof(OptionSetValue).FullName)
            {
                return Activator.CreateInstance(
                    targetType,
                    Convert(ReadProperty(source, "Value"), typeof(int)));
            }

            if (targetName == typeof(Entity).FullName)
            {
                var target = Activator.CreateInstance(targetType, ReadProperty(source, "LogicalName"));
                var id = ReadProperty(source, "Id");
                if (id != null)
                {
                    SetProperty(target, "Id", id);
                }

                var attributes = ReadProperty(source, "Attributes");
                if (attributes != null)
                {
                    SetProperty(target, "Attributes", attributes);
                }
                return target;
            }

            if (targetName == typeof(OrganizationRequest).FullName)
            {
                var target = Activator.CreateInstance(targetType, ReadProperty(source, "RequestName"));
                var parameters = ReadProperty(source, "Parameters");
                if (parameters != null)
                {
                    SetProperty(target, "Parameters", parameters);
                }
                return target;
            }

            return null;
        }

        private static object ReadProperty(object source, string name)
        {
            return source.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(source);
        }

        private static object ConvertAttributeValue(object value, Assembly targetAssembly = null)
        {
            if (value == null)
            {
                return null;
            }

            if (value is System.Management.Automation.PSObject psObject)
            {
                value = psObject.BaseObject;
            }

            targetAssembly = targetAssembly ?? typeof(Entity).Assembly;
            var sourceType = value.GetType();
            var sourceName = sourceType.FullName;
            var targetType = targetAssembly.GetType(sourceName, false, false);
            if (targetType != null && targetType != sourceType)
            {
                return Convert(value, targetType);
            }
            if (sourceName == typeof(EntityReference).FullName)
            {
                return Convert(value, typeof(EntityReference));
            }

            if (sourceName == typeof(Entity).FullName)
            {
                return Convert(value, typeof(Entity));
            }

            if (sourceName == typeof(OptionSetValue).FullName)
            {
                return new OptionSetValue((int)ReadProperty(value, "Value"));
            }

            if (TryGetDictionaryEntries(value, out var dictionaryEntries))
            {
                var copy = new Dictionary<string, object>();
                foreach (var entry in dictionaryEntries)
                {
                    copy[(string)entry.Key] = ConvertAttributeValue(entry.Value, targetAssembly);
                }
                return copy;
            }

            if (value is IEnumerable enumerable && value is not string)
            {
                return enumerable.Cast<object>().Select(item => ConvertAttributeValue(item, targetAssembly)).ToArray();
            }

            return value;
        }

        private static bool IsDictionaryType(Type type)
        {
            return typeof(IDictionary).IsAssignableFrom(type) || GetKeyValuePairType(type) != null;
        }

        private static Type GetKeyValuePairType(Type type)
        {
            var interfaces = type.IsInterface
                ? type.GetInterfaces().Concat(new[] { type })
                : type.GetInterfaces();
            return interfaces
                .Where(candidate => candidate.IsGenericType &&
                    candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                .Select(candidate => candidate.GetGenericArguments()[0])
                .FirstOrDefault(itemType => itemType.IsGenericType &&
                    itemType.GetGenericTypeDefinition() == typeof(KeyValuePair<,>));
        }

        private static bool TryGetDictionaryEntries(object source, out List<KeyValuePair<object, object>> entries)
        {
            entries = null;
            if (source == null)
            {
                return false;
            }

            if (source is IDictionary dictionary)
            {
                entries = new List<KeyValuePair<object, object>>();
                foreach (DictionaryEntry entry in dictionary)
                {
                    entries.Add(new KeyValuePair<object, object>(entry.Key, entry.Value));
                }
                return true;
            }

            var pairType = GetKeyValuePairType(source.GetType());
            if (pairType == null || source is not IEnumerable enumerable)
            {
                return false;
            }

            var keyProperty = pairType.GetProperty("Key");
            var valueProperty = pairType.GetProperty("Value");
            entries = new List<KeyValuePair<object, object>>();
            foreach (var item in enumerable)
            {
                entries.Add(new KeyValuePair<object, object>(
                    keyProperty.GetValue(item),
                    valueProperty.GetValue(item)));
            }
            return true;
        }

        private static object CreateDictionary(Type targetType, IEnumerable<KeyValuePair<object, object>> entries)
        {
            object result;
            if (targetType.IsInterface || targetType.IsAbstract)
            {
                var pairType = GetKeyValuePairType(targetType);
                result = pairType == null
                    ? new Hashtable()
                    : Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(pairType.GetGenericArguments()));
            }
            else
            {
                result = Activator.CreateInstance(targetType);
            }

            foreach (var entry in entries)
            {
                SetDictionaryEntry(result, entry.Key, entry.Value, result.GetType().Assembly);
            }
            return result;
        }

        private static void SetDictionaryEntry(object target, object key, object value, Assembly targetAssembly)
        {
            var targetType = target.GetType();
            var indexer = targetType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(property => property.Name == "Item" &&
                    property.CanWrite && property.GetIndexParameters().Length == 1);
            if (indexer != null)
            {
                var keyType = indexer.GetIndexParameters()[0].ParameterType;
                indexer.SetValue(
                    target,
                    ConvertAttributeValue(value, targetAssembly),
                    new[] { Convert(key, keyType) });
                return;
            }

            var addMethod = targetType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(method => method.Name == "Add" && method.GetParameters().Length == 2);
            if (addMethod != null)
            {
                var addParameters = addMethod.GetParameters();
                addMethod.Invoke(target, new[]
                {
                    Convert(key, addParameters[0].ParameterType),
                    Convert(value, addParameters[1].ParameterType)
                });
                return;
            }

            throw new InvalidOperationException(
                $"The dictionary type '{targetType.FullName}' has no writable indexer or Add method.");
        }

        private static object ConvertConnection(object source)
        {
            if (source is ServiceClient serviceClient)
            {
                return serviceClient;
            }

            var sourceType = source.GetType();
            var uri = sourceType.GetProperty("ConnectedOrgUriActual")?.GetValue(source) as Uri;
            var tokenProperty = sourceType.GetProperty("CurrentAccessToken");
            if (uri == null || tokenProperty == null || tokenProperty.PropertyType != typeof(string))
            {
                throw new InvalidOperationException(
                    $"The external connection type '{sourceType.FullName}' does not expose ConnectedOrgUriActual and CurrentAccessToken. " +
                    "Pass a connection created by Get-DataverseConnection, or provide an isolated ServiceClient.");
            }

            var tokenProvider = new Func<string, Task<string>>(_ =>
                Task.FromResult(tokenProperty.GetValue(source) as string));
            return new ServiceClient(uri, tokenProvider, false, null);
        }
    }
}
