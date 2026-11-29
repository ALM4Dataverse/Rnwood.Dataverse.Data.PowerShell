using System;
using System.Collections;
#if NET8_0_OR_GREATER
using System.Reflection;
using System.Runtime.Loader;
#endif
using Microsoft.Xrm.Sdk;
using Rnwood.Dataverse.Data.PowerShell.Commands;
using Xunit;

namespace Rnwood.Dataverse.Data.PowerShell.Tests.Cmdlets;

public class DataverseSdkObjectTests
{
    [Fact]
    public void NewObject_MaterializesEntityWithConstructorAndProperties()
    {
        var type = DataverseSdkObjectConverter.ResolveType("Microsoft.Xrm.Sdk.Entity");

        var entity = (Entity)DataverseSdkObjectConverter.Materialize(
            null,
            type,
            new Hashtable
            {
                ["Id"] = Guid.Parse("11111111-1111-1111-1111-111111111111")
            },
            new object[] { "account" });

        Assert.Equal("account", entity.LogicalName);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), entity.Id);
    }

    [Fact]
    public void ConvertObject_ReturnsModuleOwnedObjectUnchanged()
    {
        var source = new OrganizationRequest("new_Test")
        {
            RequestId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Parameters =
            {
                ["Target"] = new EntityReference("account", Guid.Parse("22222222-2222-2222-2222-222222222222")),
                ["Value"] = new OptionSetValue(7)
            }
        };

        var converted = (OrganizationRequest)DataverseSdkObjectConverter.Convert(
            source,
            typeof(OrganizationRequest));

        // Objects already from the isolated SDK must not be cloned, otherwise optional data
        // such as RequestId and nested SDK property values would be lost.
        Assert.Same(source, converted);
        Assert.Equal("new_Test", converted.RequestName);
        Assert.IsType<EntityReference>(converted["Target"]);
        Assert.IsType<OptionSetValue>(converted["Value"]);
        Assert.Equal(7, ((OptionSetValue)converted["Value"]).Value);
    }

#if NET8_0_OR_GREATER
    [Fact]
    public void ConvertToObject_DeeplyConvertsTypesFromAnotherLoadContext()
    {
        var externalLoadContext = new AssemblyLoadContext("external-sdk-input", isCollectible: true);
        var externalSdkAssembly = externalLoadContext.LoadFromAssemblyPath(typeof(OrganizationRequest).Assembly.Location);
        var externalRequestType = GetRequiredType(externalSdkAssembly, typeof(OrganizationRequest));
        var externalEntityReferenceType = GetRequiredType(externalSdkAssembly, typeof(EntityReference));
        var externalOptionSetValueType = GetRequiredType(externalSdkAssembly, typeof(OptionSetValue));
        var externalRequest = Activator.CreateInstance(externalRequestType, "new_Test");
        SetParameter(
            externalRequest,
            "Target",
            Activator.CreateInstance(
                externalEntityReferenceType,
                "account",
                Guid.Parse("44444444-4444-4444-4444-444444444444")));
        SetParameter(externalRequest, "Value", Activator.CreateInstance(externalOptionSetValueType, 11));

        var converted = (OrganizationRequest)DataverseSdkObjectConverter.Convert(
            externalRequest,
            typeof(OrganizationRequest));

        Assert.Equal(typeof(OrganizationRequest).Assembly, converted.GetType().Assembly);
        Assert.IsType<EntityReference>(converted["Target"]);
        Assert.IsType<OptionSetValue>(converted["Value"]);
        Assert.Equal(11, ((OptionSetValue)converted["Value"]).Value);
        externalLoadContext.Unload();
    }

    [Fact]
    public void ConvertToObject_DeeplyConvertsEntityAttributesFromAnotherLoadContext()
    {
        var externalLoadContext = new AssemblyLoadContext("external-entity-input", isCollectible: true);
        var externalSdkAssembly = externalLoadContext.LoadFromAssemblyPath(typeof(Entity).Assembly.Location);
        var externalEntityType = GetRequiredType(externalSdkAssembly, typeof(Entity));
        var externalEntityReferenceType = GetRequiredType(externalSdkAssembly, typeof(EntityReference));
        var externalOptionSetValueType = GetRequiredType(externalSdkAssembly, typeof(OptionSetValue));
        var externalEntity = Activator.CreateInstance(externalEntityType, "account");
        var externalAttributes = externalEntityType.GetProperty("Attributes")!.GetValue(externalEntity)!;
        var externalIndexer = externalAttributes.GetType().GetProperty("Item")!;
        externalIndexer.SetValue(externalAttributes, "Contoso", new object[] { "name" });
        externalIndexer.SetValue(
            externalAttributes,
            Activator.CreateInstance(
                externalEntityReferenceType,
                "contact",
                Guid.Parse("55555555-5555-5555-5555-555555555555")),
            new object[] { "primarycontactid" });
        externalIndexer.SetValue(
            externalAttributes,
            Activator.CreateInstance(externalOptionSetValueType, 5),
            new object[] { "statecode" });

        var converted = (Entity)DataverseSdkObjectConverter.Convert(externalEntity, typeof(Entity));

        Assert.Equal(typeof(Entity).Assembly, converted.GetType().Assembly);
        Assert.Equal("account", converted.LogicalName);
        Assert.Equal("Contoso", converted.Attributes["name"]);
        Assert.IsType<EntityReference>(converted.Attributes["primarycontactid"]);
        Assert.Equal(5, ((OptionSetValue)converted.Attributes["statecode"]).Value);
        externalLoadContext.Unload();
    }
#endif

    [Fact]
    public void NewObject_PopulatesReadOnlySdkCollections()
    {
        var request = (OrganizationRequest)DataverseSdkObjectConverter.Materialize(
            null,
            typeof(OrganizationRequest),
            new Hashtable
            {
                ["RequestName"] = "new_Test",
                ["Parameters"] = new Hashtable
                {
                    ["Value"] = new OptionSetValue(3)
                }
            });

        Assert.Equal("new_Test", request.RequestName);
        Assert.Equal(3, ((OptionSetValue)request["Value"]).Value);
    }

    [Fact]
    public void ResolveType_RejectsTypesOutsideIsolatedSdk()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            DataverseSdkObjectConverter.ResolveType("System.String"));

        Assert.Contains("not available in the module's isolated SDK assemblies", exception.Message);
    }

    [Fact]
    public void ResolveType_FindsMessageTypesInProxyAssembly()
    {
        var type = DataverseSdkObjectConverter.ResolveType("Microsoft.Crm.Sdk.Messages.WhoAmIRequest");

        Assert.Equal("Microsoft.Crm.Sdk.Messages.WhoAmIRequest", type.FullName);
    }

#if NET8_0_OR_GREATER
    [Fact]
    public void ConvertFromObject_DeeplyCreatesCallerAssemblyTypes()
    {
        var source = new OrganizationRequest("new_Test")
        {
            Parameters =
            {
                ["Target"] = new EntityReference("account", Guid.Parse("33333333-3333-3333-3333-333333333333")),
                ["Value"] = new OptionSetValue(9)
            }
        };

        var externalLoadContext = new AssemblyLoadContext("external-sdk", isCollectible: true);
        var externalSdkAssembly = externalLoadContext.LoadFromAssemblyPath(typeof(OrganizationRequest).Assembly.Location);
        var externalRequestType = GetRequiredType(externalSdkAssembly, typeof(OrganizationRequest));
        var externalEntityReferenceType = GetRequiredType(externalSdkAssembly, typeof(EntityReference));
        var externalOptionSetValueType = GetRequiredType(externalSdkAssembly, typeof(OptionSetValue));

        var converted = DataverseSdkObjectConverter.Convert(source, externalRequestType);

        Assert.NotSame(source, converted);
        Assert.Equal(externalSdkAssembly, converted.GetType().Assembly);
        var target = GetParameter(converted, "Target");
        Assert.Equal(externalEntityReferenceType, target.GetType());
        var value = GetParameter(converted, "Value");
        Assert.Equal(externalOptionSetValueType, value.GetType());
        Assert.Equal(9, externalOptionSetValueType.GetProperty("Value")!.GetValue(value));
        externalLoadContext.Unload();
    }
#endif

    [Fact]
    public void ConvertToObject_RejectsUnsupportedExternalConnection()
    {
        var source = new { ConnectedOrgUriActual = (Uri?)null, CurrentAccessToken = (string?)null };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DataverseSdkObjectConverter.Convert(source, typeof(Microsoft.PowerPlatform.Dataverse.Client.ServiceClient)));

        Assert.Contains("does not expose ConnectedOrgUriActual and CurrentAccessToken", exception.Message);
    }

#if NET8_0_OR_GREATER
    private static Type GetRequiredType(Assembly assembly, Type type)
    {
        return assembly.GetType(type.FullName!, throwOnError: true)!;
    }

    private static void SetParameter(object? request, string name, object? value)
    {
        var parameters = request!.GetType().GetProperty("Parameters")!.GetValue(request)!;
        parameters.GetType().GetProperty("Item")!.SetValue(parameters, value, new[] { name });
    }

    private static object GetParameter(object? request, string name)
    {
        var parameters = request!.GetType().GetProperty("Parameters")!.GetValue(request)!;
        return parameters.GetType().GetProperty("Item")!.GetValue(parameters, new[] { name })!;
    }
#endif
}
