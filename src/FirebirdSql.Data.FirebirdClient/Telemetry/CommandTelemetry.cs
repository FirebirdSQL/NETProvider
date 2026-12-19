/*
 *    The contents of this file are subject to the Initial
 *    Developer's Public License Version 1.0 (the "License");
 *    you may not use this file except in compliance with the
 *    License. You may obtain a copy of the License at
 *    https://github.com/FirebirdSQL/NETProvider/raw/master/license.txt.
 *
 *    Software distributed under the License is distributed on
 *    an "AS IS" basis, WITHOUT WARRANTY OF ANY KIND, either
 *    express or implied. See the License for the specific
 *    language governing rights and limitations under the License.
 *
 *    All Rights Reserved.
 */

//$Authors = F.D.Castel

using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using FirebirdSql.Data.FirebirdClient;

namespace FirebirdSql.Data.Telemetry;

/// <summary>
/// The span and the <c>db.client.operation.duration</c> measurement of one execution of a command.
/// </summary>
/// <remarks>
/// An instance exists only while somebody listens, and only for one execution: executing the command again starts another one.
/// It ends when the execution returns or fails, or, for a data reader, when the reader is closed or fails.
/// </remarks>
sealed class CommandTelemetry
{
	readonly Activity _activity;
	readonly long _startTimestamp;
	readonly ConnectionTelemetryInfo _connectionInfo;
	readonly string _operationName;
	readonly string _storedProcedureName;
	readonly string _querySummary;
	string _statusCode;
	string _errorType;
	bool _stopped;

	CommandTelemetry(Activity activity, long startTimestamp, ConnectionTelemetryInfo connectionInfo, string operationName, string storedProcedureName, string querySummary)
	{
		_activity = activity;
		_startTimestamp = startTimestamp;
		_connectionInfo = connectionInfo;
		_operationName = operationName;
		_storedProcedureName = storedProcedureName;
		_querySummary = querySummary;
	}

	/// <summary>
	/// Starts the telemetry of an execution of a command, or returns <see langword="null"/> when nobody listens.
	/// </summary>
	public static CommandTelemetry Start(FbConnection connection, CommandType commandType, string commandText, bool returnsSet)
	{
		string operationName = null;
		string storedProcedureName = null;
		string querySummary = null;
		if (commandType == CommandType.StoredProcedure)
		{
			// Only a bare procedure name is used: any other text (a statement, a call with arguments) can contain literals.
			storedProcedureName = TelemetryHelper.GetProcedureName(commandText);
			if (storedProcedureName != null)
			{
				// The statement FbCommand builds for the procedure.
				operationName = returnsSet ? "SELECT" : "EXECUTE PROCEDURE";
				querySummary = $"{operationName} {storedProcedureName}";
			}
		}
		return Start(connection, commandText, operationName, storedProcedureName, querySummary, batchSize: null);
	}

	/// <summary>
	/// Starts the telemetry of an execution of a batch command, or returns <see langword="null"/> when nobody listens.
	/// </summary>
	public static CommandTelemetry StartBatch(FbConnection connection, string commandText, int batchSize)
	{
		// A batch with a single parameter set is a single operation.
		return batchSize == 1
			? Start(connection, commandText, operationName: null, storedProcedureName: null, querySummary: null, batchSize: null)
			: Start(connection, commandText, SemanticConventions.BatchOperationValue, storedProcedureName: null, querySummary: null, batchSize);
	}

	static CommandTelemetry Start(FbConnection connection, string commandText, string operationName, string storedProcedureName, string querySummary, int? batchSize)
	{
		var tracing = FbActivitySource.HasListeners;
		var metrics = FbMetrics.OperationDuration.Enabled;
		if (!tracing && !metrics)
			return null;

		var connectionInfo = ConnectionTelemetryInfo.Get(connection.InnerConnection.ConnectionStringOptions);
		var startTimestamp = metrics ? Stopwatch.GetTimestamp() : 0;

		var activity = default(Activity);
		if (tracing)
		{
			var tags = new TagList();
			connectionInfo.AddTags(ref tags);
			if (operationName != null)
			{
				tags.Add(SemanticConventions.DbOperationName, operationName);
			}
			if (storedProcedureName != null)
			{
				tags.Add(SemanticConventions.DbStoredProcedureName, storedProcedureName);
			}
			if (querySummary != null)
			{
				tags.Add(SemanticConventions.DbQuerySummary, querySummary);
			}
			if (batchSize != null)
			{
				tags.Add(SemanticConventions.DbOperationBatchSize, batchSize.Value);
			}
			if (FbTelemetry.IsQueryTextTracingEnabled && storedProcedureName == null)
			{
				tags.Add(SemanticConventions.DbQueryText, commandText);
			}

			// {db.query.summary}, else {db.operation.name} {target}, else {target}; the target being db.namespace.
			var spanName = querySummary
				?? (operationName != null ? $"{operationName} {connectionInfo.Namespace}" : connectionInfo.Namespace)
				?? SemanticConventions.DbSystemNameValue;
			activity = FbActivitySource.Start(spanName, tags);
		}

		if (activity == null && startTimestamp == 0)
			return null;

		return new CommandTelemetry(activity, startTimestamp, connectionInfo, operationName, storedProcedureName, querySummary);
	}

	/// <summary>
	/// Adds the parameter values to the span, when <see cref="FbTelemetry.IsParameterTracingEnabled"/>.
	/// </summary>
	/// <param name="parameters">The parameters of the command.</param>
	/// <param name="namedParameters">The named parameters found in the command text, empty when it uses positional ones.</param>
	public void SetParameters(FbParameterCollection parameters, IReadOnlyList<string> namedParameters)
	{
		if (_activity is not { IsAllDataRequested: true } || !FbTelemetry.IsParameterTracingEnabled || parameters.Count == 0)
			return;

		if (namedParameters.Count > 0)
		{
			// The key is the name of the placeholder, without the '@'; a placeholder used twice is exported once.
			var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			for (var i = 0; i < namedParameters.Count; i++)
			{
				var name = namedParameters[i];
				var key = name.StartsWith('@') ? name.Substring(1) : name;
				if (!keys.Add(key))
					continue;
				var index = parameters.IndexOf(name, i);
				if (index != -1)
				{
					SetParameterTag(key, parameters[index]);
				}
			}
		}
		else
		{
			// Positional placeholders are bound to the parameters in order; the key is the zero-based index.
			for (var i = 0; i < parameters.Count; i++)
			{
				SetParameterTag(i.ToString(CultureInfo.InvariantCulture), parameters[i]);
			}
		}
	}

	/// <summary>
	/// Marks the operation as failed, without ending it.
	/// </summary>
	public void SetError(Exception exception)
	{
		var (statusCode, errorType) = TelemetryHelper.ClassifyError(exception);
		SetError(statusCode, errorType, exception.Message);
	}

	/// <summary>
	/// Marks a batch as failed, without ending it, when any of its items failed.
	/// </summary>
	/// <remarks>
	/// The items that fail do not throw: they are reported in the result. The first failure is recorded.
	/// </remarks>
	public void SetBatchResult(FbBatchNonQueryResult result)
	{
		if (result.AllSuccess)
			return;
		foreach (var item in result)
		{
			if (!item.IsSuccess && item.Exception != null)
			{
				SetError(item.Exception);
				return;
			}
		}
		SetError(null, typeof(FbException).FullName, null);
	}

	/// <summary>
	/// Marks the operation as failed and ends it.
	/// </summary>
	public void Fail(Exception exception)
	{
		if (_stopped)
			return;
		SetError(exception);
		Stop();
	}

	/// <summary>
	/// Ends the operation: stops the span and records its duration. Later calls do nothing.
	/// </summary>
	public void Stop()
	{
		if (_stopped)
			return;
		_stopped = true;

		if (_activity != null)
		{
			FbActivitySource.Stop(_activity);
		}

		if (_startTimestamp != 0 && FbMetrics.OperationDuration.Enabled)
		{
			// The measurement equals the span duration, when there is a span.
			var duration = _activity?.Duration ?? Stopwatch.GetElapsedTime(_startTimestamp);

			var tags = new TagList();
			_connectionInfo.AddTags(ref tags);
			if (_operationName != null)
			{
				tags.Add(SemanticConventions.DbOperationName, _operationName);
			}
			if (_storedProcedureName != null)
			{
				tags.Add(SemanticConventions.DbStoredProcedureName, _storedProcedureName);
			}
			if (_querySummary != null)
			{
				tags.Add(SemanticConventions.DbQuerySummary, _querySummary);
			}
			if (_statusCode != null)
			{
				tags.Add(SemanticConventions.DbResponseStatusCode, _statusCode);
			}
			if (_errorType != null)
			{
				tags.Add(SemanticConventions.ErrorType, _errorType);
			}
			FbMetrics.OperationDuration.Record(duration.TotalSeconds, tags);
		}
	}

	void SetError(string statusCode, string errorType, string message)
	{
		_statusCode = statusCode;
		_errorType = errorType;

		if (_activity is { IsAllDataRequested: true })
		{
			if (statusCode != null)
			{
				_activity.SetTag(SemanticConventions.DbResponseStatusCode, statusCode);
			}
			_activity.SetTag(SemanticConventions.ErrorType, errorType);
			_activity.SetStatus(ActivityStatusCode.Error, FbTelemetry.IsErrorMessageTracingEnabled ? message : null);
		}
	}

	void SetParameterTag(string key, FbParameter parameter)
	{
		var value = TelemetryHelper.FormatParameterValue(parameter.InternalValue);
		if (value != null)
		{
			_activity.SetTag(SemanticConventions.DbQueryParameterPrefix + key, value);
		}
	}
}
