using Microsoft.PowerPlatform.Dataverse.Client;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Management.Automation;
using System.Reflection;
using System.Text;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
	/// <summary>
	/// Base class for cmdlets that interact with a Dataverse organization service.
	/// </summary>
	public abstract class OrganizationServiceCmdlet : PSCmdlet
    {
		private ServiceClient _connection;

		/// <summary>
		/// Gets or sets the Dataverse connection to use for the cmdlet.
		/// </summary>
		[Parameter(Mandatory = false, HelpMessage = "Dataverse connection from Get-DataverseConnection. SDK assemblies are isolated by this module; convert external connections with ConvertTo-DataverseSdkObject before passing them. If omitted, uses the default connection.")]
        public virtual ServiceClient Connection 
		{ 
			get { return _connection; }
			set { _connection = value; }
		}

		/// <summary>
		/// Initializes the cmdlet processing and resolves the connection.
		/// </summary>
		protected override void BeginProcessing()
		{
			base.BeginProcessing();

			// If no connection was provided, try to use the default
			if (_connection == null)
			{
				_connection = DefaultConnectionManager.DefaultConnection;
				
				if (_connection == null)
				{
					ThrowTerminatingError(new ErrorRecord(
						new InvalidOperationException("No connection provided and no default connection is set. Either provide a -Connection parameter or set a default connection using: Get-DataverseConnection -SetAsDefault <parameters>"),
						"NoConnection",
						ErrorCategory.InvalidOperation,
						null));
				}
			}
		}

		/// <summary>
		/// Gets the base language code of the organization.
		/// </summary>
		/// <returns>The base language code.</returns>
		protected int GetBaseLanguageCode()
		{
			// Retrieve the organization to get the base language code
			var whoAmIRequest = new OrganizationRequest("WhoAmI");
			var whoAmIResponse = Connection.Execute(whoAmIRequest);
			var organizationId = (Guid)whoAmIResponse["OrganizationId"];

			var retrieveRequest = new RetrieveRequest
			{
				Target = new EntityReference("organization", organizationId),
				ColumnSet = new ColumnSet("languagecode")
			};

			var retrieveResponse = (RetrieveResponse)Connection.Execute(retrieveRequest);
			var organization = retrieveResponse.Entity;

			return (int)organization["languagecode"];
		}
	}
}