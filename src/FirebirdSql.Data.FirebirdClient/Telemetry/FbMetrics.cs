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

using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using FirebirdSql.Data.Common;
using FirebirdSql.Data.FirebirdClient;

namespace FirebirdSql.Data.Telemetry;

static class FbMetrics
{
	// The boundaries the semantic conventions advise for db.client.operation.duration.
	static readonly double[] DurationBucketBoundaries = [0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10];

	static readonly Meter Meter = new(FbTelemetry.MeterName, TelemetryHelper.Version);

	public static readonly Histogram<double> OperationDuration = Meter.CreateHistogram<double>(
		"db.client.operation.duration",
		unit: "s",
		description: "Duration of database client operations.",
		tags: null,
		advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = DurationBucketBoundaries });

	static readonly Histogram<double> ConnectionCreateTime = Meter.CreateHistogram<double>(
		"db.client.connection.create_time",
		unit: "s",
		description: "The time it took to create a new connection.",
		tags: null,
		advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = DurationBucketBoundaries });

	static FbMetrics()
	{
		Meter.CreateObservableUpDownCounter(
			"db.client.connection.count",
			ObserveConnectionCount,
			unit: "{connection}",
			description: "The number of connections that are currently in state described by the state attribute.");

		Meter.CreateObservableUpDownCounter(
			"db.client.connection.limit",
			ObserveConnectionLimit,
			unit: "{connection}",
			description: "The maximum number of open connections allowed.");
	}

	/// <summary>
	/// Returns the timestamp to pass to <see cref="RecordConnectionCreateTime"/>, or 0 when nobody listens.
	/// </summary>
	public static long StartConnectionCreate() =>
		ConnectionCreateTime.Enabled ? Stopwatch.GetTimestamp() : 0;

	/// <summary>
	/// Records the time it took to establish a physical connection to the server.
	/// </summary>
	public static void RecordConnectionCreateTime(long startTimestamp, ConnectionString options)
	{
		if (startTimestamp == 0 || !ConnectionCreateTime.Enabled)
			return;
		ConnectionCreateTime.Record(Stopwatch.GetElapsedTime(startTimestamp).TotalSeconds, ConnectionTelemetryInfo.Get(options).PoolTags);
	}

	static IEnumerable<Measurement<int>> ObserveConnectionCount()
	{
		var pools = FbConnectionPoolManager.Instance.GetStatistics();
		var measurements = new List<Measurement<int>>(pools.Count * 2);
		foreach (var pool in pools)
		{
			measurements.Add(new Measurement<int>(pool.Idle, pool.Info.IdlePoolTags));
			measurements.Add(new Measurement<int>(pool.Used, pool.Info.UsedPoolTags));
		}
		return measurements;
	}

	static IEnumerable<Measurement<int>> ObserveConnectionLimit()
	{
		var pools = FbConnectionPoolManager.Instance.GetStatistics();
		var measurements = new List<Measurement<int>>(pools.Count);
		foreach (var pool in pools)
		{
			measurements.Add(new Measurement<int>(pool.Limit, pool.Info.PoolTags));
		}
		return measurements;
	}
}
