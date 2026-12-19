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
using FirebirdSql.Data.Common;
using FirebirdSql.Data.FirebirdClient;

namespace FirebirdSql.Data.Telemetry;

/// <summary>
/// The attributes that describe the database of a connection string.
/// None of them is taken from the credentials (user, password, role, crypt key).
/// </summary>
sealed class ConnectionTelemetryInfo
{
	readonly object _serverPort;

	/// <summary>
	/// <c>db.namespace</c>: the database path or alias, as written in the connection string.
	/// </summary>
	public string Namespace { get; }

	/// <summary>
	/// <c>server.address</c>, or <see langword="null"/> for the embedded server.
	/// </summary>
	public string ServerAddress { get; }

	/// <summary>
	/// <c>server.port</c>, or <see langword="null"/> when it is the default port or there is no server address.
	/// </summary>
	public int? ServerPort { get; }

	/// <summary>
	/// <c>db.client.connection.pool.name</c>: the database in Firebird notation, <c>host[/port]:database</c>.
	/// </summary>
	public string PoolName { get; }

	public KeyValuePair<string, object>[] PoolTags { get; }
	public KeyValuePair<string, object>[] IdlePoolTags { get; }
	public KeyValuePair<string, object>[] UsedPoolTags { get; }

	ConnectionTelemetryInfo(ConnectionString options)
	{
		Namespace = options.Database;
		if (options.ServerType != FbServerType.Embedded && !string.IsNullOrEmpty(options.DataSource))
		{
			ServerAddress = options.DataSource;
			if (options.Port != ConnectionString.DefaultValuePortNumber)
			{
				ServerPort = options.Port;
				_serverPort = options.Port;
			}
		}
		PoolName = BuildPoolName(ServerAddress, ServerPort, Namespace);

		var poolNameTag = new KeyValuePair<string, object>(SemanticConventions.DbClientConnectionPoolName, PoolName);
		PoolTags = [poolNameTag];
		IdlePoolTags = [poolNameTag, new(SemanticConventions.DbClientConnectionState, SemanticConventions.ConnectionStateIdleValue)];
		UsedPoolTags = [poolNameTag, new(SemanticConventions.DbClientConnectionState, SemanticConventions.ConnectionStateUsedValue)];
	}

	public static ConnectionTelemetryInfo Get(ConnectionString options) =>
		options.TelemetryInfo ??= new ConnectionTelemetryInfo(options);

	/// <summary>
	/// Adds <c>db.system.name</c>, <c>db.namespace</c>, <c>server.address</c> and <c>server.port</c>.
	/// </summary>
	public void AddTags(ref TagList tags)
	{
		tags.Add(SemanticConventions.DbSystemName, SemanticConventions.DbSystemNameValue);
		if (Namespace != null)
		{
			tags.Add(SemanticConventions.DbNamespace, Namespace);
		}
		if (ServerAddress != null)
		{
			tags.Add(SemanticConventions.ServerAddress, ServerAddress);
		}
		if (_serverPort != null)
		{
			tags.Add(SemanticConventions.ServerPort, _serverPort);
		}
	}

	static string BuildPoolName(string serverAddress, int? serverPort, string database)
	{
		if (serverAddress == null)
			return database;
		var host = serverAddress.Contains(':') ? $"[{serverAddress}]" : serverAddress;
		return serverPort != null
			? $"{host}/{serverPort}:{database}"
			: $"{host}:{database}";
	}
}
