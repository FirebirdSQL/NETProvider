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

namespace FirebirdSql.Data.FirebirdClient;

/// <summary>
/// Tracing and metrics emitted by the provider, following the OpenTelemetry semantic conventions for database clients.
/// </summary>
/// <remarks>
/// Subscribe with <c>TracerProviderBuilder.AddSource(FbTelemetry.ActivitySourceName)</c>
/// and <c>MeterProviderBuilder.AddMeter(FbTelemetry.MeterName)</c>.
/// While no listener is subscribed, nothing is collected and no telemetry object is created per command or connection.
/// </remarks>
public static class FbTelemetry
{
	/// <summary>
	/// The name of the <see cref="System.Diagnostics.ActivitySource"/> the provider emits its spans from.
	/// </summary>
	public const string ActivitySourceName = "FirebirdSql.Data.FirebirdClient";

	/// <summary>
	/// The name of the <see cref="System.Diagnostics.Metrics.Meter"/> the provider emits its metrics from.
	/// </summary>
	public const string MeterName = "FirebirdSql.Data.FirebirdClient";

	/// <summary>
	/// Whether spans carry the command text in <c>db.query.text</c>.
	/// </summary>
	public static bool IsQueryTextTracingEnabled { get; private set; } = false;

	/// <summary>
	/// Whether spans carry the parameter values in <c>db.query.parameter.&lt;key&gt;</c>.
	/// </summary>
	public static bool IsParameterTracingEnabled { get; private set; } = false;

	/// <summary>
	/// Whether the status description of a failed span carries the exception message.
	/// </summary>
	public static bool IsErrorMessageTracingEnabled { get; private set; } = false;

	/// <summary>
	/// Adds the command text to spans, as <c>db.query.text</c>.
	/// </summary>
	/// <remarks>
	/// The text is recorded as written, without sanitization: literals in it (values, credentials) are exported.
	/// </remarks>
	public static void EnableQueryTextTracing(bool enable = true) =>
		IsQueryTextTracingEnabled = enable;

	/// <summary>
	/// Adds the parameter values to spans, as <c>db.query.parameter.&lt;key&gt;</c>.
	/// </summary>
	/// <remarks>
	/// This setting is independent of <see cref="Logging.FbLogManager.EnableParameterLogging(bool)"/>.
	/// </remarks>
	public static void EnableParameterTracing(bool enable = true) =>
		IsParameterTracingEnabled = enable;

	/// <summary>
	/// Sets the status description of failed spans to the exception message.
	/// </summary>
	/// <remarks>
	/// Firebird error messages can contain data, e.g. the rejected value of a constraint or a conversion.
	/// </remarks>
	public static void EnableErrorMessageTracing(bool enable = true) =>
		IsErrorMessageTracingEnabled = enable;
}
