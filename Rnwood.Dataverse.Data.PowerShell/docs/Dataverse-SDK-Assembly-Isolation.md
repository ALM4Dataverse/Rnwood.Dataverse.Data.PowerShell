# Dataverse SDK assembly isolation

## SYNOPSIS
Explains Dataverse SDK assembly isolation and how to construct or convert SDK objects for use with this module.

## DESCRIPTION
The module loads the Microsoft Dataverse/XRM SDK assemblies in a private load context. This prevents a different SDK version loaded by the host or another module from changing the type identity used by these cmdlets.

As a result, an object that has the same full type name from another SDK assembly is not the same .NET type. Do not use `New-Object Microsoft.Xrm.Sdk.Entity`, SDK type literals, or SDK objects returned by another module directly with a cmdlet parameter documented as a raw SDK type.

Use the module-owned types instead:

```powershell
$request = New-DataverseSdkObject Microsoft.Xrm.Sdk.OrganizationRequest `
    -Property @{ RequestName = 'WhoAmI' }
Invoke-DataverseRequest -Request $request
```

Convert an object graph from another SDK assembly with `ConvertTo-DataverseSdkObject`:

```powershell
$request = ConvertTo-DataverseSdkObject $externalRequest `
    -TypeName Microsoft.Xrm.Sdk.OrganizationRequest
$connection = ConvertTo-DataverseSdkObject $externalConnection `
    -TypeName Microsoft.PowerPlatform.Dataverse.Client.ServiceClient
```

To pass module-owned SDK objects to a caller's SDK assembly, supply the caller's `[Type]` to `ConvertFrom-DataverseSdkObject`:

```powershell
$externalRequest = ConvertFrom-DataverseSdkObject $request `
    -Type ([Microsoft.Xrm.Sdk.OrganizationRequest])
```

The conversion is deep for supported SDK graph values, including requests, entities, entity references, option values, dictionaries, and arrays. Connections are special: conversion into the module requires a connection exposing `ConnectedOrgUriActual` and `CurrentAccessToken`; conversion out only produces the requested caller type when that type has a compatible public constructor and properties.

Every parameter or output documented as `ServiceClient`, `OrganizationRequest`, `EntityMetadata`, `AttributeMetadata`, `EntityKeyMetadata`, `RelationshipMetadataBase`, `OrganizationDetail`, or another `Microsoft.Xrm.Sdk` type is subject to this rule. Parameters documented as `PSObject`, hashtables, strings, GUIDs, or primitive values are not affected.
