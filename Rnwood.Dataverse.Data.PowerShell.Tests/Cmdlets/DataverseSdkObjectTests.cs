using System;
using System.Collections;
using System.Linq;
using System.Runtime.Loader;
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
    public void ConvertObject_DeeplyCopiesRequestAndSdkValues()
    {
        var source = new OrganizationRequest("new_Test")
        {
            Parameters =
            {
                ["Target"] = new EntityReference("account", Guid.Parse("22222222-2222-2222-2222-222222222222")),
                ["Value"] = new OptionSetValue(7)
            }
        };

        var converted = (OrganizationRequest)DataverseSdkObjectConverter.Convert(
            source,
            typeof(OrganizationRequest));

        Assert.NotSame(source, converted);
        Assert.Equal("new_Test", converted.RequestName);
        Assert.IsType<EntityReference>(converted["Target"]);
        Assert.IsType<OptionSetValue>(converted["Value"]);
        Assert.Equal(7, ((OptionSetValue)converted["Value"]).Value);
    }

    [Fact]
    public void ConvertToObject_DeeplyConvertsTypesFromAnotherLoadContext()
    {
        var externalLoadContext = new AssemblyLoadContext("external-sdk-input", isCollectible: true);
        var externalSdkAssembly = externalLoadContext.LoadFromAssemblyPath(typeof(OrganizationRequest).Assembly.Location);
        var externalRequestType = externalSdkAssembly.GetType(typeof(OrganizationRequest).FullName, throwOnError: true);
        var externalEntityReferenceType = externalSdkAssembly.GetType(typeof(EntityReference).FullName, throwOnError: true);
        var externalOptionSetValueType = externalSdkAssembly.GetType(typeof(OptionSetValue).FullName, throwOnError: true);
        var externalRequest = Activator.CreateInstance(externalRequestType, "new_Test");
        var externalParameters = (System.Collections.IDictionary)externalRequestType
            .GetProperty("Parameters").GetValue(externalRequest);
        externalParameters["Target"] = Activator.CreateInstance(
            externalEntityReferenceType,
            "account",
            Guid.Parse("44444444-4444-4444-4444-444444444444"));
        externalParameters["Value"] = Activator.CreateInstance(externalOptionSetValueType, 11);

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
        var externalRequestType = externalSdkAssembly.GetType(typeof(OrganizationRequest).FullName, throwOnError: true);
        var externalEntityReferenceType = externalSdkAssembly.GetType(typeof(EntityReference).FullName, throwOnError: true);
        var externalOptionSetValueType = externalSdkAssembly.GetType(typeof(OptionSetValue).FullName, throwOnError: true);

        var converted = DataverseSdkObjectConverter.Convert(source, externalRequestType);

        Assert.NotSame(source, converted);
        Assert.Equal(externalSdkAssembly, converted.GetType().Assembly);
        var target = (System.Collections.IDictionary)converted.GetType().GetProperty("Parameters").GetValue(converted);
        Assert.Equal(externalEntityReferenceType, target["Target"].GetType());
        Assert.Equal(externalOptionSetValueType, target["Value"].GetType());
        Assert.Equal(9, externalOptionSetValueType.GetProperty("Value").GetValue(target["Value"]));
        externalLoadContext.Unload();
    }

    [Fact]
    public void ConvertToObject_RejectsUnsupportedExternalConnection()
    {
        var source = new { ConnectedOrgUriActual = (Uri)null, CurrentAccessToken = (string)null };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DataverseSdkObjectConverter.Convert(source, typeof(Microsoft.PowerPlatform.Dataverse.Client.ServiceClient)));

        Assert.Contains("does not expose ConnectedOrgUriActual and CurrentAccessToken", exception.Message);
    }
}
