---
external help file: Rnwood.Dataverse.Data.PowerShell.Cmdlets.dll-Help.xml
Module Name: Rnwood.Dataverse.Data.PowerShell
online version:
schema: 2.0.0
---

# ConvertTo-DataverseSdkObject

## SYNOPSIS
Deeply converts an SDK object graph to the isolated Dataverse SDK types used by this module.

## SYNTAX

```
ConvertTo-DataverseSdkObject [-InputObject] <Object> [[-TypeName] <String>]
 [<CommonParameters>]
```

## DESCRIPTION
Converts objects created by another Dataverse/XRM SDK assembly load context into equivalent types from this module's isolated SDK assemblies. Nested entity references, entities, option values, dictionaries, and request parameters are copied. Connections exposing `ConnectedOrgUriActual` and `CurrentAccessToken` are converted to an isolated token-backed `ServiceClient`.

To convert a module-owned SDK object back to a caller's SDK assembly, use `ConvertFrom-DataverseSdkObject` and pass the caller's `[Type]`.

## EXAMPLES

### Example 1: Convert an external request
```powershell
$request = ConvertTo-DataverseSdkObject $externalRequest
Invoke-DataverseRequest -Request $request
```

### Example 2: Convert an external connection
```powershell
$connection = ConvertTo-DataverseSdkObject $externalConnection `
    -TypeName Microsoft.PowerPlatform.Dataverse.Client.ServiceClient
Get-DataverseRecord -Connection $connection -TableName account -Top 1
```

## PARAMETERS

### -InputObject
Object to convert. Nested SDK objects are converted recursively.

### -TypeName
Optional target SDK type. By default, the input object's full type name is used.
