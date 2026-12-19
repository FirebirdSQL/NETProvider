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

//$Authors = Jiri Cincura (jiri@cincura.net)

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FirebirdSql.Data.Common;

namespace FirebirdSql.Data.Client.Managed.Version12;

internal class GdsDatabase : Version11.GdsDatabase
{
	public override bool UseUtf8ParameterBuffer => true;

	public GdsDatabase(GdsConnection connection)
		: base(connection)
	{ }

	public override StatementBase CreateStatement()
	{
		return new GdsStatement(this);
	}

	public override StatementBase CreateStatement(TransactionBase transaction)
	{
		return new GdsStatement(this, (Version10.GdsTransaction)transaction);
	}

	// Cancelling is usually done from another thread while the connection is busy (FbCommand.Cancel, a cancelled
	// token), so the packet is sent on its own instead of through Xdr, whose output buffer belongs to that thread.
	public override void CancelOperation(short kind)
	{
		try
		{
			_connection.SendOutOfBand(CancelOperationPacket(kind));
			// no response, this is out-of-band
		}
		catch (IOException ex)
		{
			throw IscException.ForIOException(ex);
		}
	}
	public override async ValueTask CancelOperationAsync(short kind, CancellationToken cancellationToken = default)
	{
		try
		{
			await _connection.SendOutOfBandAsync(CancelOperationPacket(kind), cancellationToken).ConfigureAwait(false);
			// no response, this is out-of-band
		}
		catch (IOException ex)
		{
			throw IscException.ForIOException(ex);
		}
	}

	static byte[] CancelOperationPacket(short kind)
	{
		var packet = new byte[8];
		Buffer.BlockCopy(TypeEncoder.EncodeInt32(IscCodes.op_cancel), 0, packet, 0, 4);
		Buffer.BlockCopy(TypeEncoder.EncodeInt32(kind), 0, packet, 4, 4);
		return packet;
	}
}
