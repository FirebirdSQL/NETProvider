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

//$Authors = F.D.Castel (fdcastel@gmail.com)

using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using FirebirdSql.Data.Client.Managed;
using FirebirdSql.Data.Common;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[NoServerCategory]
public class CancelOperationTests
{
	[TestCase(false)]
	[TestCase(true)]
	public async Task CancelOperationSendsOnlyTheCancelPacket(bool async)
	{
		// The thread that owns the connection has half a request in its output buffer when another thread cancels: only
		// op_cancel goes out, and the half request stays for that thread to finish and flush.
		var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var connection = new GdsConnection("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port, 10);
		try
		{
			connection.Connect();
			using var server = listener.AcceptTcpClient();
			server.ReceiveTimeout = 10_000;
			var database = new Client.Managed.Version12.GdsDatabase(connection);

			connection.Xdr.Write(IscCodes.op_execute);
			if (async)
				await database.CancelOperationAsync(IscCodes.fb_cancel_raise);
			else
				database.CancelOperation(IscCodes.fb_cancel_raise);
			CollectionAssert.AreEqual(new byte[] { 0, 0, 0, IscCodes.op_cancel, 0, 0, 0, IscCodes.fb_cancel_raise }, Receive(server, 8));

			connection.Xdr.Flush();
			CollectionAssert.AreEqual(new byte[] { 0, 0, 0, IscCodes.op_execute }, Receive(server, 4));
		}
		finally
		{
			connection.Disconnect();
			listener.Stop();
		}
	}

	static byte[] Receive(TcpClient client, int count)
	{
		var buffer = new byte[count];
		var stream = client.GetStream();
		var read = 0;
		while (read < count)
		{
			var n = stream.Read(buffer, read, count - read);
			if (n == 0)
				Assert.Fail($"connection closed after {read} of {count} bytes");
			read += n;
		}
		return buffer;
	}
}
