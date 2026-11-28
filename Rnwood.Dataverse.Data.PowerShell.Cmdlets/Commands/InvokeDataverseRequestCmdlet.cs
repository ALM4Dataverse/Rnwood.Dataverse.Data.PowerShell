using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Management.Automation;
using Microsoft.Crm.Sdk.Messages;

using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.PowerPlatform.Dataverse.Client;
using System.Collections;
using Newtonsoft.Json;
using System.Threading;

namespace Rnwood.Dataverse.Data.PowerShell.Commands
{
	///<summary>Invokes a Dataverse request.</summary>
	[Cmdlet("Invoke", "DataverseRequest")]
	public partial class InvokeDataverseRequestCmdlet : RetryableOrganizationServiceCmdlet
	{
		/// <summary>
		/// Request to execute
		/// </summary>
		[Parameter(ParameterSetName = "Request", Mandatory = true, HelpMessage = "Request to execute. The module uses isolated SDK assemblies; use New-DataverseSdkObject or ConvertTo-DataverseSdkObject for SDK requests created outside this module.", ValueFromRemainingArguments = true, ValueFromPipeline = true)]
		public object Request { get; set; }
		/// <summary>
		/// Name of the Dataverse request to execute. This should be the message name (e.g., WhoAmI, RetrieveMultiple, or a custom action name like myapi_EscalateCase).
		/// </summary>
		[Parameter(ParameterSetName = "NameAndInputs", Mandatory = true, Position = 0, HelpMessage = "Name of the Dataverse request to execute. This should be the message name (e.g., WhoAmI, RetrieveMultiple, or a custom action name like myapi_EscalateCase).")]
		public string RequestName { get; set; }
		/// <summary>
		/// Hashtable of parameters to pass to the request. Keys are parameter names and values are parameter values.
		/// </summary>
		[Parameter(ParameterSetName = "NameAndInputs", Mandatory = false, Position = 1, HelpMessage = "Hashtable of parameters to pass to the request. Keys are parameter names and values are parameter values.")]
		public Hashtable Parameters { get; set; } = new Hashtable();

		/// <summary>
		/// Return the raw OrganizationResponse instead of converting to a PSObject.
		/// </summary>
		[Parameter(ParameterSetName = "NameAndInputs", HelpMessage = "Return the raw OrganizationResponse instead of converting to a PSObject.")]
		public SwitchParameter Raw { get; set; }

		/// <summary>
		/// HTTP method to use for the REST API call (e.g., GET, POST, PATCH, DELETE).
		/// </summary>
		[Parameter(ParameterSetName = "REST", Mandatory = true, Position = 0, HelpMessage = "HTTP method to use for the REST API call (e.g., GET, POST, PATCH, DELETE).")]
		public System.Net.Http.HttpMethod Method { get; set; }
		/// <summary>
		/// Resource name for the REST API call (e.g., 'accounts' or 'myapi_Example'). Do not include the full path like '/api/data/v9.2/accounts' as the organization URL and API version are automatically added.
		/// </summary>
		[Parameter(ParameterSetName = "REST", Mandatory = true, Position = 1, HelpMessage = "Resource name for the REST API call (e.g., 'accounts' or 'myapi_Example'). Do not include the full path - the organization URL and API version are automatically added.")]
		public string Path { get; set; }
		/// <summary>
		/// Body of the REST API request. Can be a string (JSON) or a PSObject which will be converted to JSON.
		/// </summary>
		[Parameter(ParameterSetName = "REST", Mandatory = false, Position = 2, HelpMessage = "Body of the REST API request. Can be a string (JSON) or a PSObject which will be converted to JSON.")]
		public PSObject Body { get; set; } = "";
		/// <summary>
		/// Hashtable of custom HTTP headers to include in the REST API request.
		/// </summary>
		[Parameter(ParameterSetName = "REST", Mandatory = false, HelpMessage = "Hashtable of custom HTTP headers to include in the REST API request.")]
		public Hashtable CustomHeaders { get; set; } = new Hashtable();

        /// <summary>
        /// Controls the maximum number of requests sent to Dataverse in one batch (where possible) to improve throughput. Specify 1 to disable.
        /// </summary>
        [Parameter(ParameterSetName = "Request", HelpMessage = "Controls the maximum number of requests sent to Dataverse in one batch (where possible) to improve throughput. Specify 1 to disable.")]
        [Parameter(ParameterSetName = "NameAndInputs", HelpMessage = "Controls the maximum number of requests sent to Dataverse in one batch (where possible) to improve throughput. Specify 1 to disable.")]
		public uint BatchSize { get; set; } = 1;

		/// <summary>
		/// Specifies the types of business logic (for example plugins) to bypass
		/// </summary>
		[Parameter(ParameterSetName = "Request", HelpMessage = "Specifies the types of business logic (for example plugins) to bypass")]
		[Parameter(ParameterSetName = "NameAndInputs", HelpMessage = "Specifies the types of business logic (for example plugins) to bypass")]
		public CustomLogicBypassableOrganizationServiceCmdlet.BusinessLogicTypes[] BypassBusinessLogicExecution { get; set; }

		/// <summary>
		/// Specifies the IDs of plugin steps to bypass
		/// </summary>
		[Parameter(ParameterSetName = "Request", HelpMessage = "Specifies the IDs of plugin steps to bypass")]
		[Parameter(ParameterSetName = "NameAndInputs", HelpMessage = "Specifies the IDs of plugin steps to bypass")]
		public Guid[] BypassBusinessLogicExecutionStepIds { get; set; }

		private RequestBatchProcessor _batchProcessor;
		private CancellationTokenSource _userCancellationCts;
		private EntityMetadataFactory _entityMetadataFactory;
		private DataverseEntityConverter _entityConverter;

		/// <summary>
		/// Initializes the cmdlet.
		/// </summary>
		protected override void BeginProcessing()
		{
			base.BeginProcessing();

			// Initialize metadata factory and converter only for NameAndInputs parameter set when Raw is not specified
			if (ParameterSetName == "NameAndInputs" && !Raw)
			{
				_entityMetadataFactory = new EntityMetadataFactory(Connection);
				_entityConverter = new DataverseEntityConverter(Connection, _entityMetadataFactory);
			}

			// initialize cancellation token source for this pipeline invocation
			_userCancellationCts = new CancellationTokenSource();

			if (BatchSize > 1)
			{
				_batchProcessor = new RequestBatchProcessor(
					BatchSize,
					Connection,
					WriteVerbose,
					(obj) => WriteObject(obj),
					(err) => WriteError(err),
					ShouldProcess,
					() => Stopping,
					_userCancellationCts.Token,
					BypassBusinessLogicExecution,
					BypassBusinessLogicExecutionStepIds);
			}
		}

		/// <summary>
		/// Processes the cmdlet request and writes the response to the pipeline.
		/// </summary>
		protected override void ProcessRecord()
		{
			base.ProcessRecord();

			if (ParameterSetName == "REST")
			{
				ValidateRestPath(Path);

				var headers = new Dictionary<string, List<string>>();
				foreach (DictionaryEntry kvp in CustomHeaders.Cast<DictionaryEntry>())
				{
					headers[(string)kvp.Key] = new List<string>(new[] { (string)kvp.Value });
				}

				string bodyString = "";
				if (Body != null)
				{
					if (Body.ImmediateBaseObject is string bs)
					{
						bodyString = bs;
					} else
					{
						// Detect PowerShell version - PowerShell 5.1 doesn't support -Depth parameter
						var psVersionResult = InvokeCommand.NewScriptBlock("$PSVersionTable.PSVersion.Major").Invoke();
						int psMajorVersion = (int)psVersionResult.FirstOrDefault()?.BaseObject;
						
						// PowerShell 5.1 doesn't support -Depth parameter, use it only for PS 6+
						string convertToJsonScript = psMajorVersion >= 6 
							? "param($body); $body | ConvertTo-Json -Depth 100" 
							: "param($body); $body | ConvertTo-Json";
						bodyString = (string)InvokeCommand.NewScriptBlock(convertToJsonScript).Invoke(Body).First().ImmediateBaseObject;
					}
				}

				System.Net.Http.HttpResponseMessage response = ExecuteRestRequest(Method, Path, bodyString, headers);
				response.EnsureSuccessStatusCode();
				string responseBody = response.Content.ReadAsStringAsync().Result;
				
				// Detect PowerShell version - PowerShell 5.1 doesn't support -Depth parameter
				var psVersionResult2 = InvokeCommand.NewScriptBlock("$PSVersionTable.PSVersion.Major").Invoke();
				int psMajorVersion2 = (int)psVersionResult2.FirstOrDefault()?.BaseObject;
				
				// PowerShell 5.1 doesn't support -Depth parameter, use it only for PS 6+
				string convertFromJsonScript = psMajorVersion2 >= 6 
					? "param($response); $response | ConvertFrom-Json -Depth 100" 
					: "param($response); $response | ConvertFrom-Json";
				var result = InvokeCommand.NewScriptBlock(convertFromJsonScript).Invoke(responseBody);
				WriteObject(result);
			}
			else
			{
				OrganizationRequest request;
				if (ParameterSetName == "Request")
				{
					request = (OrganizationRequest)DataverseSdkObjectConverter.Convert(Request, typeof(OrganizationRequest));
				}
				else
				{
					request = new OrganizationRequest(RequestName);
					request.Parameters.AddRange(Parameters.Cast<DictionaryEntry>().Select(e => new KeyValuePair<string, object>((string)e.Key, UnwrapPSObject(e.Value))));
				}

				// Apply bypass parameters to the request
				QueryHelpers.ApplyBypassBusinessLogicExecution(request, BypassBusinessLogicExecution, BypassBusinessLogicExecutionStepIds);

				// If batching is enabled, queue the request for batch execution
				if (_batchProcessor != null)
				{
					var inputObj = request != null ? PSObject.AsPSObject(request) : null;
					var context = new RequestOperationContext(
						inputObj,
						request,
						Retries,
						InitialRetryDelay,
						WriteVerbose,
						(err) => WriteError(err),
						(obj) => WriteObject(obj),
						ShouldProcess,
						_entityConverter);

					context.Request = request;
					context.RetriesRemaining = Retries;

					WriteVerbose($"Added request {request?.GetType().Name ?? RequestName} to batch");
					_batchProcessor.QueueOperation(context);
				}
				else
				{
					// Non-batched: execute with retry wrapper already provided by base class
					var response = ExecuteWithRetry(request);
					
					// Convert response to PSObject if we have a converter
					if (_entityConverter != null)
					{
						var convertedResponse = _entityConverter.ConvertResponseToPSObject(response);
						WriteObject(convertedResponse);
					}
					else
					{
						WriteObject(response);
					}
				}
			}
		}

		/// <summary>Completes cmdlet processing.</summary>
		protected override void EndProcessing()
		{
			base.EndProcessing();

			if (_batchProcessor != null)
			{
				_batchProcessor.Flush();
				_batchProcessor.ProcessRetries();
			}

			_userCancellationCts?.Dispose();
			_userCancellationCts = null;
		}

		/// <summary>
		/// Called when the user cancels the cmdlet.
		/// </summary>
		protected override void StopProcessing()
		{
			try
			{
				_userCancellationCts?.Cancel();
			}
			catch { }
			base.StopProcessing();
		}

		private System.Net.Http.HttpResponseMessage ExecuteRestRequest(System.Net.Http.HttpMethod method, string path, string body, Dictionary<string, List<string>> headers)
		{
			var restCapableWrapper = DataverseConnectionExtensions.TryGetRestCapableWrapper(Connection)
				?? DataverseConnectionExtensions.GetCloneableWrapper?.Invoke(Connection) as IRestCapableServiceClient;
			if (restCapableWrapper != null)
			{
				return restCapableWrapper.ExecuteWebRequest(method, path, body, headers, _userCancellationCts?.Token ?? CancellationToken.None);
			}

			return Connection.ExecuteWebRequest(method, path, body, headers);
		}

		internal static void ValidateRestPath(string path)
		{
			if (path == null)
			{
				throw new ArgumentNullException(nameof(path));
			}

			// The SDK expects a relative resource/navigation path, not a fully-qualified Web API path.
			var pathPortion = path.Split('?')[0];
			if (pathPortion.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ||
				pathPortion.StartsWith("api/", StringComparison.OrdinalIgnoreCase))
			{
				throw new ArgumentException(
					$"The Path parameter should not start with '/api/' or 'api/'. " +
					$"Provide the resource name or navigation path (e.g., 'accounts', 'WhoAmI', or 'entities(id)/Microsoft.Dynamics.CRM.action') " +
					$"rather than a full path like '/api/data/v9.2/accounts'. " +
					$"The organization URL and API version are automatically added by the connection. " +
					$"Current value: '{path}'",
					nameof(path));
			}
		}

		/// <summary>
		/// Unwraps a PSObject value to its base object if needed.
		/// This prevents serialization errors when SDK objects like EntityReference or OptionSetValue
		/// are wrapped in PSObject and passed to OrganizationRequest.Parameters.
		/// </summary>
		/// <param name="value">The value to unwrap</param>
		/// <returns>The unwrapped base object if value is a PSObject wrapping a non-PSCustomObject, otherwise the original value</returns>
		private static object UnwrapPSObject(object value)
		{
			// Unwrap PSObject if it's not wrapping a PSCustomObject
			// This pattern matches the one used in DataverseEntityConverter.cs
			if (value is PSObject psObject && !(psObject.BaseObject is PSCustomObject))
			{
				return psObject.BaseObject;
			}
			return value;
		}
	}
}
