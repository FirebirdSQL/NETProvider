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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using FirebirdSql.Data.Logging;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[TestFixtureSource(typeof(FbServerTypeTestFixtureSource), nameof(FbServerTypeTestFixtureSource.Default))]
[TestFixtureSource(typeof(FbServerTypeTestFixtureSource), nameof(FbServerTypeTestFixtureSource.Embedded))]
public class FbTelemetryTests : FbTestsBase
{
	const string OperationDuration = "db.client.operation.duration";
	const string ConnectionCreateTime = "db.client.connection.create_time";
	const string ConnectionCount = "db.client.connection.count";
	const string ConnectionLimit = "db.client.connection.limit";

	public FbTelemetryTests(FbServerType serverType, bool compression, FbWireCrypt wireCrypt)
		: base(serverType, compression, wireCrypt)
	{ }

	[TearDown]
	public override async Task TearDown()
	{
		FbTelemetry.EnableQueryTextTracing(false);
		FbTelemetry.EnableParameterTracing(false);
		FbTelemetry.EnableErrorMessageTracing(false);
		FbLogManager.EnableParameterLogging(false);
		await base.TearDown();
	}

	[Test]
	public async Task SpanHasTheConnectionAttributes()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test", Connection))
		{
			await command.ExecuteScalarAsync();
		}

		var span = collector.SingleSpan();
		Assert.AreEqual(ActivityKind.Client, span.Kind);
		Assert.AreEqual(collector.Root.SpanId, span.ParentSpanId);
		Assert.AreEqual(Connection.Database, span.DisplayName);
		Assert.AreEqual("firebirdsql", span.GetTagItem("db.system.name"));
		Assert.AreEqual(Connection.Database, span.GetTagItem("db.namespace"));
		Assert.AreEqual(ExpectedServerAddress, span.GetTagItem("server.address"));
		Assert.AreEqual(ExpectedServerPort, span.GetTagItem("server.port"));
		Assert.AreEqual(ActivityStatusCode.Unset, span.Status);
		Assert.IsNull(span.GetTagItem("db.operation.name"), "The operation is not parsed out of the command text.");
		Assert.IsNull(span.GetTagItem("db.query.summary"));
		Assert.IsNull(span.GetTagItem("db.query.text"), "The command text is opt-in.");
		Assert.IsNull(span.GetTagItem("error.type"));
	}

	[Test]
	public async Task SamplersSeeTheAttributesAtCreation()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test", Connection))
		{
			await command.ExecuteScalarAsync();
		}

		var tags = collector.SamplerTags.Single().ToDictionary(x => x.Key, x => x.Value);
		Assert.AreEqual("firebirdsql", tags["db.system.name"]);
		Assert.AreEqual(Connection.Database, tags["db.namespace"]);
		Assert.AreEqual(ExpectedServerAddress, tags.GetValueOrDefault("server.address"));
		Assert.AreEqual(ExpectedServerPort, tags.GetValueOrDefault("server.port"));
	}

	[Test]
	public void SynchronousExecutionDoesNotLeaveTheSpanCurrent()
	{
		using var collector = new TelemetryCollector();

		using (var command = new FbCommand("select int_field from test", Connection))
		{
			var reader = command.ExecuteReader();
			Assert.AreSame(collector.Root, Activity.Current, "A span that is still open must not become the parent of unrelated work.");

			// Work the application does while the reader is open, under another activity.
			var appWork = new Activity("app-work").Start();
			reader.Dispose();
			Assert.AreSame(appWork, Activity.Current, "Ending the span must not restore the activity that was current when it started.");
			appWork.Stop();
		}

		Assert.IsTrue(collector.SingleSpan().IsStopped);
	}

	[Test]
	public async Task EachExecutionOfAPreparedCommandHasItsOwnSpan()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test where int_field = @id", Connection))
		{
			command.Parameters.Add("@id", FbDbType.Integer);
			await command.PrepareAsync();
			for (var i = 0; i < 3; i++)
			{
				command.Parameters[0].Value = i;
				await command.ExecuteScalarAsync();
			}
			// Executing synchronously, too.
			command.ExecuteScalar();
		}

		Assert.AreEqual(4, collector.Stopped.Count);
		Assert.AreEqual(4, collector.Stopped.Select(x => x.SpanId).Distinct().Count());
		Assert.IsEmpty(collector.Started.Where(x => !x.IsStopped));
		Assert.AreEqual(4, collector.Measurements(OperationDuration).Count());
	}

	[Test]
	public async Task ReaderSpanEndsWhenAllRowsAreRead()
	{
		using var collector = new TelemetryCollector();

		await using (var transaction = await Connection.BeginTransactionAsync())
		await using (var command = new FbCommand("select int_field from test", Connection, transaction))
		{
			var reader = await command.ExecuteReaderAsync();
			var span = collector.Started.Single();
			Assert.IsFalse(span.IsStopped, "The span covers the reading of the rows.");

			while (await reader.ReadAsync())
			{ }
			Assert.IsTrue(span.IsStopped, "The span ends with the last row, not when the reader is disposed later.");

			await Task.Delay(TimeSpan.FromSeconds(1));
			await reader.DisposeAsync();
			Assert.Less(span.Duration, TimeSpan.FromSeconds(1));
			Assert.AreEqual(1, collector.Measurements(OperationDuration).Count());

			await transaction.CommitAsync();
		}
	}

	[Test]
	public void ReaderSpanEndsOnCloseWhenClosingCommitsTheImplicitTransaction()
	{
		using var collector = new TelemetryCollector();

		using (var command = new FbCommand("select int_field from test", Connection))
		{
			var reader = command.ExecuteReader();
			var span = collector.Started.Single();
			while (reader.Read())
			{ }
			Assert.IsFalse(span.IsStopped, "Closing the reader commits the implicit transaction, which is part of the operation.");

			reader.Close();
			Assert.IsTrue(span.IsStopped);
		}
	}

	[Test]
	public async Task ReaderSpanFailsWhenFetchingFails()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select 1 / (int_field - int_field) from test", Connection))
		{
			await using (var reader = await command.ExecuteReaderAsync())
			{
				var span = collector.Started.Single();
				Assert.IsFalse(span.IsStopped);

				var exception = Assert.ThrowsAsync<FbException>(() => reader.ReadAsync());

				Assert.IsTrue(span.IsStopped, "The span ends when the reader fails.");
				Assert.AreEqual(ActivityStatusCode.Error, span.Status);
				Assert.AreEqual(exception.SQLSTATE, span.GetTagItem("error.type"));
				Assert.AreEqual(exception.SQLSTATE, span.GetTagItem("db.response.status_code"));
			}
		}

		var measurement = collector.Measurements(OperationDuration).Single();
		Assert.IsNotNull(measurement.Tag("error.type"));
	}

	[Test]
	public void ReaderSpanFailsWhenFetchingFailsSynchronously()
	{
		using var collector = new TelemetryCollector();

		using (var command = new FbCommand("select 1 / (int_field - int_field) from test", Connection))
		{
			using (var reader = command.ExecuteReader())
			{
				var span = collector.Started.Single();
				Assert.IsFalse(span.IsStopped);

				var exception = Assert.Throws<FbException>(() => reader.Read());

				Assert.IsTrue(span.IsStopped, "The span ends when the reader fails.");
				Assert.AreEqual(ActivityStatusCode.Error, span.Status);
				Assert.AreEqual(exception.SQLSTATE, span.GetTagItem("error.type"));
			}
		}

		Assert.IsNotNull(collector.Measurements(OperationDuration).Single().Tag("error.type"));
	}

	[Test]
	public async Task FailedSpanCarriesTheSqlStateAndNoMessage()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select * from non_existing_table where secret = 'swordfish'", Connection))
		{
			var exception = Assert.ThrowsAsync<FbException>(() => command.ExecuteReaderAsync());
			Assert.IsNotEmpty(exception.SQLSTATE);

			var span = collector.SingleSpan();
			Assert.AreEqual(ActivityStatusCode.Error, span.Status);
			Assert.IsNull(span.StatusDescription, "The message is opt-in: it can contain data.");
			Assert.AreEqual(exception.SQLSTATE, span.GetTagItem("error.type"));
			Assert.AreEqual(exception.SQLSTATE, span.GetTagItem("db.response.status_code"));
			Assert.IsEmpty(span.Events, "Exceptions are not recorded as span events.");

			var measurement = collector.Measurements(OperationDuration).Single();
			Assert.AreEqual(exception.SQLSTATE, measurement.Tag("error.type"));
			Assert.AreEqual(exception.SQLSTATE, measurement.Tag("db.response.status_code"));
		}
	}

	[Test]
	public void FailedSpanCarriesTheMessageWhenEnabled()
	{
		FbTelemetry.EnableErrorMessageTracing();
		using var collector = new TelemetryCollector();

		using (var command = new FbCommand("select * from non_existing_table", Connection))
		{
			var exception = Assert.Throws<FbException>(() => command.ExecuteNonQuery());

			Assert.AreEqual(exception.Message, collector.SingleSpan().StatusDescription);
		}
	}

	[Test]
	public async Task QueryTextIsOptIn()
	{
		const string CommandText = "select count(*) from test where varchar_field = 'IRow Number 1'";

		using (var collector = new TelemetryCollector())
		{
			await using (var command = new FbCommand(CommandText, Connection))
			{
				await command.ExecuteScalarAsync();
			}
			Assert.IsNull(collector.SingleSpan().GetTagItem("db.query.text"));
		}

		FbTelemetry.EnableQueryTextTracing();
		using (var collector = new TelemetryCollector())
		{
			await using (var command = new FbCommand(CommandText, Connection))
			{
				await command.ExecuteScalarAsync();
			}
			Assert.AreEqual(CommandText, collector.SingleSpan().GetTagItem("db.query.text"));
			Assert.AreEqual(CommandText, collector.SamplerTags.Single().Single(x => x.Key == "db.query.text").Value);
			Assert.IsNull(collector.Measurements(OperationDuration).Single().Tag("db.query.text"), "Metrics never carry the command text.");
		}
	}

	[Test]
	public async Task ParametersAreOptInAndIndependentOfParameterLogging()
	{
		FbLogManager.EnableParameterLogging();
		using (var collector = new TelemetryCollector())
		{
			await using (var command = new FbCommand("select count(*) from test where int_field = @id", Connection))
			{
				command.Parameters.Add("@id", 1);
				await command.ExecuteScalarAsync();
			}
			Assert.IsEmpty(collector.SingleSpan().Tags.Where(x => x.Key.StartsWith("db.query.parameter.")));
		}
	}

	[Test]
	public async Task NamedParametersAreKeyedByNameAsStrings()
	{
		FbTelemetry.EnableParameterTracing();
		using var collector = new TelemetryCollector();

		await using (var transaction = await Connection.BeginTransactionAsync())
		{
			await using (var command = new FbCommand("insert into test (int_field, char_field, blob_field, varchar_field) values (@id, @nothing, @blob, cast(@id as varchar(10)))", Connection, transaction))
			{
				command.Parameters.Add("@id", 1000);
				command.Parameters.Add("@nothing", DBNull.Value);
				command.Parameters.Add("@blob", new byte[] { 0xCA, 0xFE });
				await command.ExecuteNonQueryAsync();
			}
			await transaction.RollbackAsync();
		}

		var parameters = collector.SingleSpan().Tags.Where(x => x.Key.StartsWith("db.query.parameter.")).ToDictionary(x => x.Key, x => x.Value);
		CollectionAssert.AreEquivalent(new[] { "db.query.parameter.id", "db.query.parameter.blob" }, parameters.Keys, "Keyed by the placeholder name, without '@'; a NULL is not exported; a placeholder used twice is exported once.");
		Assert.AreEqual("1000", parameters["db.query.parameter.id"]);
		Assert.AreEqual("CAFE", parameters["db.query.parameter.blob"]);
	}

	[Test]
	public async Task PositionalParametersAreKeyedByIndex()
	{
		FbTelemetry.EnableParameterTracing();
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test where int_field = ? and varchar_field = ?", Connection))
		{
			command.Parameters.Add("@first", 1);
			command.Parameters.Add("@second", "IRow Number 1");
			await command.ExecuteScalarAsync();
		}

		var parameters = collector.SingleSpan().Tags.Where(x => x.Key.StartsWith("db.query.parameter.")).ToDictionary(x => x.Key, x => x.Value);
		CollectionAssert.AreEquivalent(new[] { "db.query.parameter.0", "db.query.parameter.1" }, parameters.Keys);
		Assert.AreEqual("1", parameters["db.query.parameter.0"]);
		Assert.AreEqual("IRow Number 1", parameters["db.query.parameter.1"]);
	}

	[Test]
	public async Task StoredProcedureSpanIsNamedAfterTheProcedure()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("GETVARCHARFIELD", Connection))
		{
			command.CommandType = CommandType.StoredProcedure;
			command.Parameters.Add("@ID", 1);
			await using (var reader = await command.ExecuteReaderAsync())
			{
				while (await reader.ReadAsync())
				{ }
			}
			await command.ExecuteScalarAsync();
		}

		var spans = collector.Stopped.ToArray();
		Assert.AreEqual(2, spans.Length);

		Assert.AreEqual("SELECT GETVARCHARFIELD", spans[0].DisplayName);
		Assert.AreEqual("SELECT", spans[0].GetTagItem("db.operation.name"));
		Assert.AreEqual("GETVARCHARFIELD", spans[0].GetTagItem("db.stored_procedure.name"));
		Assert.AreEqual("SELECT GETVARCHARFIELD", spans[0].GetTagItem("db.query.summary"));

		Assert.AreEqual("EXECUTE PROCEDURE GETVARCHARFIELD", spans[1].DisplayName);
		Assert.AreEqual("EXECUTE PROCEDURE", spans[1].GetTagItem("db.operation.name"));
		Assert.AreEqual("GETVARCHARFIELD", spans[1].GetTagItem("db.stored_procedure.name"));

		var measurements = collector.Measurements(OperationDuration).ToArray();
		Assert.AreEqual("SELECT", measurements[0].Tag("db.operation.name"));
		Assert.AreEqual("GETVARCHARFIELD", measurements[0].Tag("db.stored_procedure.name"));
		Assert.AreEqual("EXECUTE PROCEDURE", measurements[1].Tag("db.operation.name"));
	}

	[Test]
	public async Task StoredProcedureTextWithArgumentsIsNotUsedAsName()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("GETVARCHARFIELD(1)", Connection))
		{
			command.CommandType = CommandType.StoredProcedure;
			await command.ExecuteScalarAsync();
		}
		await using (var command = new FbCommand("select * from GETVARCHARFIELD(2)", Connection))
		{
			command.CommandType = CommandType.StoredProcedure;
			await command.ExecuteScalarAsync();
		}

		foreach (var span in collector.Stopped)
		{
			Assert.AreEqual(Connection.Database, span.DisplayName);
			Assert.IsNull(span.GetTagItem("db.stored_procedure.name"));
			Assert.IsNull(span.GetTagItem("db.operation.name"));
			Assert.IsNull(span.GetTagItem("db.query.summary"));
		}
		Assert.AreEqual(2, collector.Stopped.Count);
	}

	[Test]
	public async Task InvalidCommandTypeBehavesTheSameWithAListener()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test", Connection))
		{
			command.CommandType = (CommandType)42;
			Assert.AreEqual(100, await command.ExecuteScalarAsync());
		}

		Assert.AreEqual(Connection.Database, collector.SingleSpan().DisplayName);
	}

	[Test]
	public async Task BatchIsOneOperation()
	{
		if (!EnsureServerType(FbServerType.Default))
			return;
		if (!EnsureServerVersionAtLeast(new Version(4, 0, 0, 0)))
			return;

		using var collector = new TelemetryCollector();

		await using (var transaction = await Connection.BeginTransactionAsync())
		{
			await using (var command = new FbBatchCommand("insert into test (int_field) values (@id)", Connection, transaction))
			{
				for (var i = 0; i < 3; i++)
				{
					command.AddBatchParameters().Add("@id", 1000 + i);
				}
				var result = await command.ExecuteNonQueryAsync();
				Assert.IsTrue(result.AllSuccess);
			}
			await transaction.RollbackAsync();
		}

		var span = collector.SingleSpan();
		Assert.AreEqual($"BATCH {Connection.Database}", span.DisplayName);
		Assert.AreEqual("BATCH", span.GetTagItem("db.operation.name"));
		Assert.AreEqual(3, span.GetTagItem("db.operation.batch.size"));
		Assert.AreEqual(ActivityStatusCode.Unset, span.Status);
		Assert.AreEqual("BATCH", collector.Measurements(OperationDuration).Single().Tag("db.operation.name"));
	}

	[Test]
	public async Task BatchWithAFailedItemIsAFailedOperation()
	{
		if (!EnsureServerType(FbServerType.Default))
			return;
		if (!EnsureServerVersionAtLeast(new Version(4, 0, 0, 0)))
			return;

		using var collector = new TelemetryCollector();

		await using (var transaction = await Connection.BeginTransactionAsync())
		{
			await using (var command = new FbBatchCommand("insert into test (int_field) values (@id)", Connection, transaction))
			{
				command.MultiError = true;
				command.AddBatchParameters().Add("@id", 1000);
				command.AddBatchParameters().Add("@id", 1);
				var result = await command.ExecuteNonQueryAsync();
				Assert.IsFalse(result.AllSuccess);

				var span = collector.SingleSpan();
				Assert.AreEqual(ActivityStatusCode.Error, span.Status);
				Assert.AreEqual(result[1].Exception.SQLSTATE, span.GetTagItem("error.type"));
			}
			await transaction.RollbackAsync();
		}
	}

	[Test]
	public async Task BatchOfOneIsASingleOperation()
	{
		if (!EnsureServerType(FbServerType.Default))
			return;
		if (!EnsureServerVersionAtLeast(new Version(4, 0, 0, 0)))
			return;

		using var collector = new TelemetryCollector();

		await using (var transaction = await Connection.BeginTransactionAsync())
		{
			await using (var command = new FbBatchCommand("insert into test (int_field) values (@id)", Connection, transaction))
			{
				command.AddBatchParameters().Add("@id", 1000);
				await command.ExecuteNonQueryAsync();
			}
			await transaction.RollbackAsync();
		}

		var span = collector.SingleSpan();
		Assert.AreEqual(Connection.Database, span.DisplayName);
		Assert.IsNull(span.GetTagItem("db.operation.name"));
		Assert.IsNull(span.GetTagItem("db.operation.batch.size"));
	}

	[Test]
	public async Task MetricsWorkWithoutTracing()
	{
		using var collector = new TelemetryCollector(tracing: false);

		await using (var command = new FbCommand("select count(*) from test", Connection))
		{
			await command.ExecuteScalarAsync();
		}

		var measurement = collector.Measurements(OperationDuration).Single();
		Assert.Greater(measurement.Value, 0);
		Assert.AreEqual("firebirdsql", measurement.Tag("db.system.name"));
		Assert.AreEqual(Connection.Database, measurement.Tag("db.namespace"));
		Assert.AreEqual(ExpectedServerAddress, measurement.Tag("server.address"));
		Assert.AreEqual(ExpectedServerPort, measurement.Tag("server.port"));
		Assert.IsNull(measurement.Tag("error.type"));
	}

	[Test]
	public async Task OperationDurationEqualsSpanDuration()
	{
		using var collector = new TelemetryCollector();

		await using (var command = new FbCommand("select count(*) from test", Connection))
		{
			await command.ExecuteScalarAsync();
		}

		Assert.AreEqual(collector.SingleSpan().Duration.TotalSeconds, collector.Measurements(OperationDuration).Single().Value);
	}

	[Test]
	public async Task ConnectionCreateTimeIsRecordedOnlyForNewPhysicalConnections()
	{
		var connectionString = BuildPooledConnectionString();
		using var collector = new TelemetryCollector();

		for (var i = 0; i < 3; i++)
		{
			await using (var connection = new FbConnection(connectionString))
			{
				await connection.OpenAsync();
			}
		}

		var measurement = collector.Measurements(ConnectionCreateTime).Single();
		Assert.AreEqual(ExpectedPoolName, measurement.Tag("db.client.connection.pool.name"));
	}

	[Test]
	public async Task PoolMetricsCountIdleAndUsedConnections()
	{
		var connectionString = BuildPooledConnectionString();
		using var collector = new TelemetryCollector();

		await using (var connection1 = new FbConnection(connectionString))
		await using (var connection2 = new FbConnection(connectionString))
		{
			await connection1.OpenAsync();
			await connection2.OpenAsync();
			await connection2.CloseAsync();

			collector.RecordObservableInstruments();
			Assert.AreEqual(1, collector.PoolCount(ExpectedPoolName, "used"));
			Assert.AreEqual(1, collector.PoolCount(ExpectedPoolName, "idle"));
			var limit = collector.Measurements(ConnectionLimit).Last(x => (string)x.Tag("db.client.connection.pool.name") == ExpectedPoolName);
			Assert.GreaterOrEqual(limit.Value, 7);
		}

		collector.RecordObservableInstruments();
		Assert.AreEqual(0, collector.PoolCount(ExpectedPoolName, "used"));
		Assert.AreEqual(2, collector.PoolCount(ExpectedPoolName, "idle"));
	}

	[Test]
	public async Task NothingExportedContainsThePassword()
	{
		var builder = BuildConnectionStringBuilder(ServerType, Compression, WireCrypt);
		builder.Pooling = true;
		var password = builder.Password;
		Assert.IsNotEmpty(password);

		FbTelemetry.EnableErrorMessageTracing();
		using var collector = new TelemetryCollector();

		await using (var connection = new FbConnection(builder.ToString()))
		{
			await connection.OpenAsync();
			await using (var command = new FbCommand("select count(*) from test", connection))
			{
				await command.ExecuteScalarAsync();
			}
			await using (var command = new FbCommand("select * from non_existing_table", connection))
			{
				Assert.ThrowsAsync<FbException>(() => command.ExecuteScalarAsync());
			}
			collector.RecordObservableInstruments();
		}

		var values = collector.Stopped.SelectMany(x => x.TagObjects.Select(t => t.Value).Append(x.DisplayName).Append(x.StatusDescription))
			.Concat(collector.AllMeasurements.SelectMany(x => x.Tags.Select(t => t.Value)))
			.Select(x => Convert.ToString(x))
			.Where(x => x != null)
			.ToList();
		Assert.IsNotEmpty(values);
		Assert.IsEmpty(values.Where(x => x.Contains(password, StringComparison.OrdinalIgnoreCase)));
	}

	string ExpectedServerAddress => ServerType == FbServerType.Default ? FbTestsSetup.DataSource : null;

	object ExpectedServerPort => ServerType == FbServerType.Default && FbTestsSetup.Port != 3050 ? FbTestsSetup.Port : null;

	string ExpectedPoolName => ServerType == FbServerType.Default
		? FbTestsSetup.Port != 3050
			? $"{FbTestsSetup.DataSource}/{FbTestsSetup.Port}:{Connection.Database}"
			: $"{FbTestsSetup.DataSource}:{Connection.Database}"
		: Connection.Database;

	string BuildPooledConnectionString()
	{
		var builder = BuildConnectionStringBuilder(ServerType, Compression, WireCrypt);
		builder.Pooling = true;
		builder.MaxPoolSize = 7;
		return builder.ToString();
	}

	internal sealed class TelemetryCollector : IDisposable
	{
		readonly ActivityListener _activityListener;
		readonly MeterListener _meterListener;
		readonly ConcurrentQueue<Measurement> _measurements = new ConcurrentQueue<Measurement>();

		public Activity Root { get; }
		public ConcurrentQueue<Activity> Started { get; } = new ConcurrentQueue<Activity>();
		public ConcurrentQueue<Activity> Stopped { get; } = new ConcurrentQueue<Activity>();
		public ConcurrentQueue<KeyValuePair<string, object>[]> SamplerTags { get; } = new ConcurrentQueue<KeyValuePair<string, object>[]>();
		public IReadOnlyCollection<Measurement> AllMeasurements => _measurements;

		public TelemetryCollector(bool tracing = true, bool metrics = true)
		{
			// Only the spans of this test are collected: the children of this root.
			Root = new Activity(nameof(FbTelemetryTests)).Start();
			var traceId = Root.TraceId;

			if (tracing)
			{
				_activityListener = new ActivityListener
				{
					ShouldListenTo = source => source.Name == FbTelemetry.ActivitySourceName,
					Sample = (ref ActivityCreationOptions<ActivityContext> options) =>
					{
						if (options.Parent.TraceId == traceId)
						{
							SamplerTags.Enqueue(options.Tags?.ToArray() ?? Array.Empty<KeyValuePair<string, object>>());
						}
						return ActivitySamplingResult.AllDataAndRecorded;
					},
					ActivityStarted = activity =>
					{
						if (activity.TraceId == traceId)
							Started.Enqueue(activity);
					},
					ActivityStopped = activity =>
					{
						if (activity.TraceId == traceId)
							Stopped.Enqueue(activity);
					},
				};
				ActivitySource.AddActivityListener(_activityListener);
			}

			if (metrics)
			{
				_meterListener = new MeterListener
				{
					InstrumentPublished = (instrument, listener) =>
					{
						if (instrument.Meter.Name == FbTelemetry.MeterName)
							listener.EnableMeasurementEvents(instrument);
					},
				};
				_meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => _measurements.Enqueue(new Measurement(instrument.Name, value, tags.ToArray())));
				_meterListener.SetMeasurementEventCallback<int>((instrument, value, tags, _) => _measurements.Enqueue(new Measurement(instrument.Name, value, tags.ToArray())));
				_meterListener.Start();
			}
		}

		public Activity SingleSpan()
		{
			Assert.AreEqual(1, Started.Count, "Spans started.");
			Assert.AreEqual(1, Stopped.Count, "Spans stopped.");
			return Stopped.Single();
		}

		public IEnumerable<Measurement> Measurements(string instrumentName) =>
			_measurements.Where(x => x.InstrumentName == instrumentName);

		public void RecordObservableInstruments() =>
			_meterListener.RecordObservableInstruments();

		public double PoolCount(string poolName, string state) =>
			Measurements(ConnectionCount).Last(x => (string)x.Tag("db.client.connection.pool.name") == poolName && (string)x.Tag("db.client.connection.state") == state).Value;

		public void Dispose()
		{
			_meterListener?.Dispose();
			_activityListener?.Dispose();
			Root.Stop();
		}
	}

	internal sealed record Measurement(string InstrumentName, double Value, KeyValuePair<string, object>[] Tags)
	{
		public object Tag(string key) => Tags.FirstOrDefault(x => x.Key == key).Value;
	}
}
