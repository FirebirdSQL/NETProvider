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

//$Authors = Daniel Friedrich

namespace FirebirdSql.Data.Client.Managed;

sealed class Rc4WireCipher : IWireCipher
{
	readonly Org.BouncyCastle.Crypto.Engines.RC4Engine _engine = new Org.BouncyCastle.Crypto.Engines.RC4Engine();

	public Rc4WireCipher(byte[] key)
	{
		_engine.Init(default, new Org.BouncyCastle.Crypto.Parameters.KeyParameter(key));
	}

	public void ProcessBytes(byte[] input, int inOff, int length, byte[] output, int outOff)
		=> _engine.ProcessBytes(input, inOff, length, output, outOff);
}
