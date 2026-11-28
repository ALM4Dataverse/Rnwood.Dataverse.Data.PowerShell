using System;
using System.Management.Automation;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
    /// <summary>
    /// Deeply converts an isolated Dataverse SDK object graph to a caller's SDK types.
    /// </summary>
    [Cmdlet(VerbsData.ConvertFrom, "DataverseSdkObject")]
    [OutputType(typeof(object))]
    public sealed class ConvertFromDataverseSdkObjectCmdlet : PSCmdlet
    {
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true,
            HelpMessage = "Object created by this module. Nested SDK objects are converted recursively.")]
        [ValidateNotNull]
        public object InputObject { get; set; }

        [Parameter(Mandatory = true, Position = 1,
            HelpMessage = "The caller-owned SDK type to create, for example [Microsoft.Xrm.Sdk.Entity].")]
        [ValidateNotNull]
        public Type Type { get; set; }

        protected override void ProcessRecord()
        {
            var source = InputObject is PSObject psObject ? psObject.BaseObject : InputObject;
            WriteObject(DataverseSdkObjectConverter.Convert(source, Type));
        }
    }
}
