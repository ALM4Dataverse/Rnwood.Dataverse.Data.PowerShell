using System;
using System.Management.Automation;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
    /// <summary>
    /// Deeply converts an object graph to types from the module's isolated Dataverse SDK assemblies.
    /// </summary>
    [Cmdlet(VerbsData.ConvertTo, "DataverseSdkObject")]
    [OutputType(typeof(object))]
    public sealed class ConvertToDataverseSdkObjectCmdlet : PSCmdlet
    {
        [Parameter(Mandatory = true, Position = 0, ValueFromPipeline = true,
            HelpMessage = "Object to convert. Nested SDK objects are converted recursively.")]
        [ValidateNotNull]
        public object InputObject { get; set; }

        [Parameter(Position = 1, HelpMessage = "Target SDK type. Defaults to the input object's full type name.")]
        public string TypeName { get; set; }

        protected override void ProcessRecord()
        {
            var source = InputObject is PSObject psObject ? psObject.BaseObject : InputObject;
            var type = string.IsNullOrWhiteSpace(TypeName)
                ? DataverseSdkObjectConverter.ResolveType(source.GetType().FullName)
                : DataverseSdkObjectConverter.ResolveType(TypeName);
            WriteObject(DataverseSdkObjectConverter.Convert(source, type));
        }
    }
}
