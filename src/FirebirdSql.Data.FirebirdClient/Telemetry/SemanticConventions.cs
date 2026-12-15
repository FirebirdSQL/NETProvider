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

namespace FirebirdSql.Data.Telemetry;

// https://opentelemetry.io/docs/specs/semconv/db/database-spans/
// https://opentelemetry.io/docs/specs/semconv/db/database-metrics/
// https://opentelemetry.io/docs/specs/semconv/db/sql/
static class SemanticConventions
{
	public const string DbSystemName = "db.system.name";
	public const string DbNamespace = "db.namespace";
	public const string DbOperationName = "db.operation.name";
	public const string DbOperationBatchSize = "db.operation.batch.size";
	public const string DbStoredProcedureName = "db.stored_procedure.name";
	public const string DbQuerySummary = "db.query.summary";
	public const string DbQueryText = "db.query.text";
	public const string DbQueryParameterPrefix = "db.query.parameter.";
	public const string DbResponseStatusCode = "db.response.status_code";
	public const string DbClientConnectionPoolName = "db.client.connection.pool.name";
	public const string DbClientConnectionState = "db.client.connection.state";
	public const string ErrorType = "error.type";
	public const string ServerAddress = "server.address";
	public const string ServerPort = "server.port";

	public const string DbSystemNameValue = "firebirdsql";
	public const string ConnectionStateIdleValue = "idle";
	public const string ConnectionStateUsedValue = "used";
	public const string BatchOperationValue = "BATCH";
}
