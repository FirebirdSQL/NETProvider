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

using System.Diagnostics;
using FirebirdSql.Data.FirebirdClient;

namespace FirebirdSql.Data.Telemetry;

static class FbActivitySource
{
	static readonly ActivitySource Source = new(FbTelemetry.ActivitySourceName, TelemetryHelper.Version);

	public static bool HasListeners => Source.HasListeners();

	/// <summary>
	/// Starts a client span, with the given tags available to samplers, without making it <see cref="Activity.Current"/>.
	/// </summary>
	/// <remarks>
	/// A database span has no children of its own. A span that outlives the call which started it
	/// (the span of a data reader) must not become the parent of whatever the application does next.
	/// </remarks>
	public static Activity Start(string name, in TagList tags)
	{
		var current = Activity.Current;
		var activity = Source.StartActivity(name, ActivityKind.Client, default(ActivityContext), tags);
		if (activity != null)
		{
			Activity.Current = current;
		}
		return activity;
	}

	/// <summary>
	/// Stops the span without changing <see cref="Activity.Current"/>.
	/// </summary>
	/// <remarks>
	/// <see cref="Activity.Stop"/> restores the activity that was current when the span started,
	/// which is stale when the span ends later, e.g. when a data reader is closed.
	/// </remarks>
	public static void Stop(Activity activity)
	{
		var current = Activity.Current;
		activity.Stop();
		if (current != activity && (current == null || !current.IsStopped))
		{
			Activity.Current = current;
		}
	}
}
