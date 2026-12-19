# Telemetry (OpenTelemetry)

The provider emits traces and metrics with the .NET `System.Diagnostics` APIs (`ActivitySource` and `Meter`), following the [OpenTelemetry semantic conventions for database clients](https://opentelemetry.io/docs/specs/semconv/db/). It does not depend on the OpenTelemetry SDK: the application subscribes, and nothing is collected while nobody does.

| | Name |
|-|------|
| `ActivitySource` | `FirebirdSql.Data.FirebirdClient` (`FbTelemetry.ActivitySourceName`) |
| `Meter` | `FirebirdSql.Data.FirebirdClient` (`FbTelemetry.MeterName`) |

### Steps

* Install `FirebirdSql.Data.FirebirdClient`, `OpenTelemetry` and an exporter (e.g. `OpenTelemetry.Exporter.OpenTelemetryProtocol`) from NuGet.
* Add the source and the meter to the providers.

### Code

```csharp
using FirebirdSql.Data.FirebirdClient;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using var tracerProvider = Sdk.CreateTracerProviderBuilder()
	.AddSource(FbTelemetry.ActivitySourceName)
	.AddOtlpExporter()
	.Build();

using var meterProvider = Sdk.CreateMeterProviderBuilder()
	.AddMeter(FbTelemetry.MeterName)
	.AddOtlpExporter()
	.Build();
```

In an ASP.NET Core application (package `OpenTelemetry.Extensions.Hosting`):

```csharp
builder.Services.AddOpenTelemetry()
	.WithTracing(tracing => tracing.AddSource(FbTelemetry.ActivitySourceName))
	.WithMetrics(metrics => metrics.AddMeter(FbTelemetry.MeterName))
	.UseOtlpExporter();
```

### Traces

Every execution of `ExecuteNonQuery`, `ExecuteScalar`, `ExecuteReader` (and their `Async` versions) of `FbCommand`, and of `ExecuteNonQuery` of `FbBatchCommand`, is one `Client` span. Executing a prepared command again is another span.

The span of `ExecuteReader` ends when the last row is read, when the reader is closed or disposed, or when reading fails, whichever comes first. When closing the reader still has work to do (committing the implicit transaction of a command without a transaction, setting the output parameters of a stored procedure), the span ends when the reader is closed.

The span never becomes `Activity.Current`: whatever the application does while a reader is open is not a child of the database span.

| Attribute | Value |
|-----------|-------|
| `db.system.name` | `firebirdsql` |
| `db.namespace` | The database (path or alias) of the connection string. |
| `server.address` | The data source of the connection string. Not set for the embedded server. |
| `server.port` | The port, when it is not `3050`. |
| `db.stored_procedure.name` | For `CommandType.StoredProcedure`, when the command text is a bare procedure name (`NAME`, `"Name"` or `PACKAGE.NAME`). |
| `db.operation.name` | `EXECUTE PROCEDURE` or `SELECT` (`ExecuteReader`) for a stored procedure, `BATCH` for a batch. |
| `db.query.summary` | `{db.operation.name} {db.stored_procedure.name}`, for a stored procedure. |
| `db.operation.batch.size` | The number of parameter sets of a batch, when it is not 1. |
| `db.response.status_code` | For a failure reported by the server: the SQLSTATE, or the Firebird error code when there is no SQLSTATE. |
| `error.type` | For a failure: `db.response.status_code`, or the full name of the exception type. |
| `db.query.text` | Opt-in, see below. |
| `db.query.parameter.<key>` | Opt-in, see below. |

The span name is `db.query.summary` when there is one, else `{db.operation.name} {db.namespace}`, else `db.namespace`.

The provider does not parse the command text. A `CommandType.Text` command has no `db.operation.name`, `db.collection.name` or `db.query.summary`: they would have to be extracted from the SQL, which the semantic conventions advise against.

A failed operation has the `Error` status. A batch whose items fail without throwing (see `FbBatchNonQueryResult`) is failed too, with the error of the first failed item. Exceptions are not recorded as span events.

All attributes are set when the span starts, so samplers can use them, except the parameters and the error attributes.

### Sensitive data

Nothing that may carry application data is exported by default. Each kind is enabled separately, once, at startup:

```csharp
using FirebirdSql.Data.FirebirdClient;

// db.query.text: the command text, as written (literals included).
FbTelemetry.EnableQueryTextTracing();

// db.query.parameter.<key>: the parameter values, as strings.
FbTelemetry.EnableParameterTracing();

// The status description of failed spans: the exception message.
FbTelemetry.EnableErrorMessageTracing();
```

* `db.query.text` is not set for a stored procedure called by name: the name is already in `db.stored_procedure.name`.
* The key of a parameter is its name without the `@` (`@id` is `db.query.parameter.id`), or its zero-based index for a command with positional (`?`) parameters. `NULL` values are not exported. Binary values are exported as hexadecimal, up to 256 bytes. Parameters of batches are not exported.
* Parameter tracing is independent of `FbLogManager.EnableParameterLogging`.
* Firebird error messages can contain data, like the value rejected by a constraint.

### Metrics

| Metric | Type | Unit | Attributes |
|--------|------|------|------------|
| `db.client.operation.duration` | Histogram | `s` | The span attributes, except the opt-in ones and `db.operation.batch.size`. |
| `db.client.connection.create_time` | Histogram | `s` | `db.client.connection.pool.name` |
| `db.client.connection.count` | UpDownCounter | `{connection}` | `db.client.connection.pool.name`, `db.client.connection.state` (`idle` or `used`) |
| `db.client.connection.limit` | UpDownCounter | `{connection}` | `db.client.connection.pool.name` |

* `db.client.operation.duration` is recorded when the span ends and has the same duration. It does not need tracing to be enabled.
* `db.client.connection.create_time` is the time to establish a physical connection: it is not recorded when `Open` takes a connection from the pool.
* `db.client.connection.count` and `db.client.connection.limit` describe the connection pools. A pool is named after its database in Firebird notation, `host[/port]:database` (`database` alone for the embedded server). Pools of the same database (e.g. for different users) are reported together.
* The histograms advise the bucket boundaries of the semantic conventions: `0.001, 0.0025, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10`.

### Examples

Examples can be found in [`FbTelemetryTests`](../src/FirebirdSql.Data.FirebirdClient.Tests/FbTelemetryTests.cs).
