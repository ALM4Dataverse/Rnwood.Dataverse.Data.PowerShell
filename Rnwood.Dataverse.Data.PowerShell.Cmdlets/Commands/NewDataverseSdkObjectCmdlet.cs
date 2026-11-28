using System;
using System.Collections;
using System.Management.Automation;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
    /// <summary>
    /// Creates a Dataverse SDK object from the module's isolated SDK assemblies.
    /// </summary>
    [Cmdlet(VerbsCommon.New, "DataverseSdkObject")]
    [OutputType(typeof(object))]
    public sealed class NewDataverseSdkObjectCmdlet : PSCmdlet
    {
        [Parameter(Mandatory = true, Position = 0, HelpMessage = "Full name of the Dataverse SDK type to create.")]
        [ValidateNotNullOrEmpty]
        public string TypeName { get; set; }

        [Parameter(Position = 1, HelpMessage = "Arguments passed to a public constructor.")]
        public object[] ArgumentList { get; set; } = Array.Empty<object>();

        [Parameter(HelpMessage = "Properties to set after construction.")]
        public Hashtable Property { get; set; }

        protected override void ProcessRecord()
        {
            var type = DataverseSdkObjectConverter.ResolveType(TypeName);
            WriteObject(DataverseSdkObjectConverter.Materialize(null, type, Property, ArgumentList));
        }
    }
}
