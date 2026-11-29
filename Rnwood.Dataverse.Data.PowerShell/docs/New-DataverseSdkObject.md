---
external help file: Rnwood.Dataverse.Data.PowerShell.Cmdlets.dll-Help.xml
Module Name: Rnwood.Dataverse.Data.PowerShell
online version:
schema: 2.0.0
---

# New-DataverseSdkObject

## SYNOPSIS
Creates an object from the Dataverse SDK assemblies bundled and isolated by this module.

## SYNTAX

```
New-DataverseSdkObject [-TypeName] <String> [[-ArgumentList] <Object[]>] [-Property <Hashtable>]
 [<CommonParameters>]
```

## DESCRIPTION
Use this cmdlet instead of `New-Object` or a type literal when constructing Dataverse SDK objects. The returned object is created using the SDK assembly identity loaded by this module and can be passed to module cmdlets.

## EXAMPLES

### Example 1: Create an organization request
```powershell
$request = New-DataverseSdkObject -TypeName Microsoft.Xrm.Sdk.OrganizationRequest `
    -Property @{ RequestName = 'WhoAmI' }
Invoke-DataverseRequest -Request $request
```

### Example 2: Create an entity reference
```powershell
$target = New-DataverseSdkObject -TypeName Microsoft.Xrm.Sdk.EntityReference `
    -ArgumentList @('account', $accountId)
```

## PARAMETERS

### -TypeName
Full name of the Dataverse SDK type to create.

### -ArgumentList
Arguments passed to a public constructor.

### -Property
Properties to set after construction.
