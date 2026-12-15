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
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using FirebirdSql.Data.Common;
using FirebirdSql.Data.Telemetry;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[NoServerCategory]
public class TelemetryHelperTests
{
	[TestCase("GETVARCHARFIELD", "GETVARCHARFIELD")]
	[TestCase("  get_Field$1 ", "get_Field$1")]
	[TestCase("\"My Procedure\"", "\"My Procedure\"")]
	[TestCase("\"Say \"\"Hi\"\"\"", "\"Say \"\"Hi\"\"\"")]
	[TestCase("PKG.PROC", "PKG.PROC")]
	[TestCase("PKG.\"Proc\"", "PKG.\"Proc\"")]
	public void ProcedureNameIsTheBareIdentifier(string commandText, string expected)
	{
		Assert.AreEqual(expected, TelemetryHelper.GetProcedureName(commandText));
	}

	[TestCase(null)]
	[TestCase("")]
	[TestCase("   ")]
	[TestCase("PROC(1, 'secret')")]
	[TestCase("PROC 'secret'")]
	[TestCase("PROC 1")]
	[TestCase("EXECUTE PROCEDURE PROC 'secret'")]
	[TestCase("select * from PROC('secret')")]
	[TestCase("PROC; delete from T")]
	[TestCase("PROC -- secret")]
	[TestCase("PROC /* secret */")]
	[TestCase("A.B.C")]
	[TestCase("PKG.")]
	[TestCase(".PROC")]
	[TestCase("1PROC")]
	[TestCase("_PROC")]
	[TestCase("\"\"")]
	[TestCase("\"unterminated")]
	[TestCase("\"Proc\"x")]
	[TestCase("'secret'")]
	public void ProcedureNameIsNullForAnythingElse(string commandText)
	{
		Assert.IsNull(TelemetryHelper.GetProcedureName(commandText));
	}

	[Test]
	public void ProcedureNameIsLimitedToTheIdentifierLength()
	{
		Assert.IsNotNull(TelemetryHelper.GetProcedureName(new string('P', 63)));
		Assert.IsNull(TelemetryHelper.GetProcedureName(new string('P', 64)));
		Assert.IsNotNull(TelemetryHelper.GetProcedureName($"\"{new string('P', 63)}\""));
		Assert.IsNull(TelemetryHelper.GetProcedureName($"\"{new string('P', 64)}\""));
	}

	[Test]
	public void ParameterValuesAreFormattedAsInvariantStrings()
	{
		var culture = Thread.CurrentThread.CurrentCulture;
		// A culture with a decimal comma and a different date order.
		Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
		try
		{
			Assert.IsNull(TelemetryHelper.FormatParameterValue(null));
			Assert.IsNull(TelemetryHelper.FormatParameterValue(DBNull.Value));
			Assert.AreEqual("text", TelemetryHelper.FormatParameterValue("text"));
			Assert.AreEqual("1000", TelemetryHelper.FormatParameterValue(1000));
			Assert.AreEqual("1234.5", TelemetryHelper.FormatParameterValue(1234.5m));
			Assert.AreEqual("0.25", TelemetryHelper.FormatParameterValue(0.25d));
			Assert.AreEqual("true", TelemetryHelper.FormatParameterValue(true));
			Assert.AreEqual("2026-12-15T10:20:30.0000000", TelemetryHelper.FormatParameterValue(new DateTime(2026, 12, 15, 10, 20, 30)));
			Assert.AreEqual("2026-12-15T10:20:30.0000000-03:00", TelemetryHelper.FormatParameterValue(new DateTimeOffset(2026, 12, 15, 10, 20, 30, TimeSpan.FromHours(-3))));
			Assert.AreEqual("01:02:03.5000000", TelemetryHelper.FormatParameterValue(new TimeSpan(0, 1, 2, 3, 500)));
			Assert.AreEqual("2026-12-15", TelemetryHelper.FormatParameterValue(new DateOnly(2026, 12, 15)));
			Assert.AreEqual("10:20:30.0000000", TelemetryHelper.FormatParameterValue(new TimeOnly(10, 20, 30)));
			var guid = Guid.NewGuid();
			Assert.AreEqual(guid.ToString(), TelemetryHelper.FormatParameterValue(guid));
		}
		finally
		{
			Thread.CurrentThread.CurrentCulture = culture;
		}
	}

	[Test]
	public void BinaryParameterValuesAreHexadecimalAndTruncated()
	{
		Assert.AreEqual("CAFE", TelemetryHelper.FormatParameterValue(new byte[] { 0xCA, 0xFE }));
		Assert.AreEqual(new string('A', 512), TelemetryHelper.FormatParameterValue(Enumerable.Repeat((byte)0xAA, 256).ToArray()));
		Assert.AreEqual(new string('A', 512) + "...", TelemetryHelper.FormatParameterValue(Enumerable.Repeat((byte)0xAA, 257).ToArray()));
	}

	[Test]
	public void ArrayParameterValuesAreNotExported()
	{
		Assert.IsNull(TelemetryHelper.FormatParameterValue(new[] { 1, 2, 3 }));
	}

	[Test]
	public void ErrorIsClassifiedBySqlState()
	{
		var iscException = IscException.ForErrorCode(IscCodes.isc_arith_except);
		Assert.AreEqual(("22000", "22000"), TelemetryHelper.ClassifyError(iscException));
		Assert.AreEqual(("22000", "22000"), TelemetryHelper.ClassifyError(FbException.Create(iscException)));
	}

	[Test]
	public void ErrorWithoutSqlStateIsClassifiedByErrorCode()
	{
		const int UnmappedErrorCode = 335549999;
		var iscException = IscException.ForErrorCode(UnmappedErrorCode);
		Assert.AreEqual(string.Empty, iscException.SQLSTATE);
		Assert.AreEqual(("335549999", "335549999"), TelemetryHelper.ClassifyError(iscException));
		Assert.AreEqual(("335549999", "335549999"), TelemetryHelper.ClassifyError(FbException.Create(iscException)));
	}

	[Test]
	public void OtherErrorsAreClassifiedByType()
	{
		Assert.AreEqual(((string)null, "System.InvalidOperationException"), TelemetryHelper.ClassifyError(new InvalidOperationException("secret")));
		Assert.AreEqual(((string)null, "System.OperationCanceledException"), TelemetryHelper.ClassifyError(FbException.Create(IscException.ForErrorCode(IscCodes.isc_cancelled))));
	}

	[Test]
	public void RemoteConnectionOnTheDefaultPort()
	{
		var info = GetInfo("datasource=db.example;port=3050;database=/data/test.fdb;user=someone;password=secret");
		Assert.AreEqual("/data/test.fdb", info.Namespace);
		Assert.AreEqual("db.example", info.ServerAddress);
		Assert.IsNull(info.ServerPort);
		Assert.AreEqual("db.example:/data/test.fdb", info.PoolName);
		var tags = GetTags(info);
		Assert.AreEqual("firebirdsql", tags["db.system.name"]);
		Assert.AreEqual("/data/test.fdb", tags["db.namespace"]);
		Assert.AreEqual("db.example", tags["server.address"]);
		Assert.IsFalse(tags.ContainsKey("server.port"));
	}

	[Test]
	public void RemoteConnectionOnAnotherPort()
	{
		var info = GetInfo("database=db.example/3051:employee;user=someone;password=secret");
		Assert.AreEqual("employee", info.Namespace);
		Assert.AreEqual("db.example", info.ServerAddress);
		Assert.AreEqual(3051, info.ServerPort);
		Assert.AreEqual("db.example/3051:employee", info.PoolName);
		Assert.AreEqual(3051, GetTags(info)["server.port"]);
	}

	[Test]
	public void RemoteConnectionToAnIPv6Address()
	{
		var info = GetInfo("datasource=::1;port=3051;database=employee;user=someone;password=secret");
		Assert.AreEqual("::1", info.ServerAddress);
		Assert.AreEqual("[::1]/3051:employee", info.PoolName);
	}

	[Test]
	public void EmbeddedConnectionHasNoServer()
	{
		var info = GetInfo("servertype=Embedded;database=C:\\data\\test.fdb;user=someone;password=secret");
		Assert.AreEqual("C:\\data\\test.fdb", info.Namespace);
		Assert.IsNull(info.ServerAddress);
		Assert.IsNull(info.ServerPort);
		Assert.AreEqual("C:\\data\\test.fdb", info.PoolName);
		var tags = GetTags(info);
		Assert.IsFalse(tags.ContainsKey("server.address"));
		Assert.IsFalse(tags.ContainsKey("server.port"));
	}

	[Test]
	public void ConnectionAttributesHaveNoCredentials()
	{
		var info = GetInfo("datasource=db.example;port=3051;database=employee;user=someone;password=secret;role=boss;cryptkey=a2V5");
		var values = GetTags(info).Values.Select(x => x.ToString())
			.Concat(info.PoolTags.Select(x => x.Value.ToString()))
			.Concat([info.PoolName])
			.ToList();
		foreach (var credential in new[] { "someone", "secret", "boss", "a2V5" })
		{
			Assert.IsFalse(values.Any(x => x.Contains(credential, StringComparison.OrdinalIgnoreCase)), credential);
		}
	}

	static ConnectionTelemetryInfo GetInfo(string connectionString) =>
		ConnectionTelemetryInfo.Get(new ConnectionString(connectionString));

	static Dictionary<string, object> GetTags(ConnectionTelemetryInfo info)
	{
		var tags = new TagList();
		info.AddTags(ref tags);
		return tags.ToDictionary(x => x.Key, x => x.Value);
	}
}
