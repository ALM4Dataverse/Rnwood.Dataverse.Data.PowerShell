---
external help file: Rnwood.Dataverse.Data.PowerShell.Cmdlets.dll-Help.xml
Module Name: Rnwood.Dataverse.Data.PowerShell
online version:
schema: 2.0.0
---

# ConvertFrom-DataverseSdkObject

## SYNOPSIS
Deeply converts an isolated Dataverse SDK object graph to a caller's SDK types.

## SYNTAX

```
ConvertFrom-DataverseSdkObject [-InputObject] <Object> [-Type] <Type>
 [<CommonParameters>]
```

## DESCRIPTION
Use this cmdlet when a caller must pass a module-created SDK object to code that references a different Dataverse/XRM SDK assembly. The `-Type` value must be the caller's type, for example `[Microsoft.Xrm.Sdk.OrganizationRequest]` from the caller's assembly.

Nested requests, entities, entity references, option values, dictionaries, and arrays are converted when compatible public constructors and properties are available.

## EXAMPLES

### Example 1: Convert a request to the caller's SDK type
```powershell
$request = New-DataverseSdkObject Microsoft.Xrm.Sdk.OrganizationRequest `
    -Property @{ RequestName = 'WhoAmI' }
$externalRequest = ConvertFrom-DataverseSdkObject $request `
    -Type ([Microsoft.Xrm.Sdk.OrganizationRequest])
```

## PARAMETERS

### -InputObject
Object created by this module. Nested SDK objects are converted recursively.

### -Type
The caller-owned SDK type to create.
