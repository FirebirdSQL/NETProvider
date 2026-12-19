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

using System;
using System.Security.Cryptography;
using System.Text;
using FirebirdSql.Data.Client.Managed;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[NoServerCategory]
public class ChaChaWireCipherTests
{
	// RFC 8439, section 2.4.2 (block counter 1, "ChaCha" plugin IV = 96 bit nonce + big-endian 32 bit counter)
	[Test]
	public void Rfc8439EncryptionVector()
	{
		var key = new byte[32];
		for (var i = 0; i < key.Length; i++)
			key[i] = (byte)i;
		var iv = new byte[] { 0, 0, 0, 0, 0, 0, 0, 0x4a, 0, 0, 0, 0, 0, 0, 0, 1 };
		var plain = Encoding.ASCII.GetBytes("Ladies and Gentlemen of the class of '99: If I could offer you only one tip for the future, sunscreen would be it.");
		var expected = Convert.FromHexString(
			"6e2e359a2568f98041ba0728dd0d6981e97e7aec1d4360c20a27afccfd9fae0b" +
			"f91b65c5524733ab8f593dabcd62b3571639d624e65152ab8f530c359f0861d8" +
			"07ca0dbf500d6a6156a38e088a22b65e52bc514d16ccf806818ce91ab7793736" +
			"5af90bbf74a35be6b40b8eedf2785e42874d");

		var cipher = ChaChaWireCipher.FromKey(key, iv);
		var actual = new byte[plain.Length];
		cipher.ProcessBytes(plain, 0, plain.Length, actual, 0);

		Assert.That(actual, Is.EqualTo(expected));
	}

	[Test]
	public void EncryptAndDecryptRoundtrip([Values(8, 16)] int ivLength)
	{
		var sessionKey = new byte[32];
		new Random(42).NextBytes(sessionKey);
		var iv = new byte[ivLength];
		new Random(43).NextBytes(iv);
		iv[ivLength - 1] = 0;
		var data = new byte[1000];
		new Random(44).NextBytes(data);

		var encrypted = new byte[data.Length];
		var encryptor = new ChaChaWireCipher(sessionKey, iv);
		// uneven chunks, the stream has to be continuous across calls
		encryptor.ProcessBytes(data, 0, 1, encrypted, 0);
		encryptor.ProcessBytes(data, 1, 100, encrypted, 1);
		encryptor.ProcessBytes(data, 101, 899, encrypted, 101);

		var decrypted = new byte[data.Length];
		new ChaChaWireCipher(sessionKey, iv).ProcessBytes(encrypted, 0, encrypted.Length, decrypted, 0);

		Assert.That(encrypted, Is.Not.EqualTo(data));
		Assert.That(decrypted, Is.EqualTo(data));
	}

	[Test]
	public void KeyIsSha256OfSessionKey()
	{
		var sessionKey = Encoding.ASCII.GetBytes("0123456789abcdef0123456789abcdef-session");
		var iv = new byte[16];
		new Random(1).NextBytes(iv.AsSpan(0, 12));
		var data = new byte[200];

		var expected = new byte[data.Length];
		ChaChaWireCipher.FromKey(SHA256.HashData(sessionKey), iv).ProcessBytes(data, 0, data.Length, expected, 0);
		var actual = new byte[data.Length];
		new ChaChaWireCipher(sessionKey, iv).ProcessBytes(data, 0, data.Length, actual, 0);

		Assert.That(actual, Is.EqualTo(expected));
	}

	[Test]
	public void ChaCha64UsesSixtyFourBitCounterStartingAtZero()
	{
		// With a 64 bit nonce and counter 0 the first block must equal the IETF block of the nonce placed in the last 8 bytes,
		// 32 bit counter 0, and the leading nonce word set to the high counter word (0).
		var key = SHA256.HashData(new byte[32]);
		var iv8 = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
		var iv16 = new byte[16];
		Array.Copy(iv8, 0, iv16, 4, 8);

		var a = new byte[64];
		var b = new byte[64];
		ChaChaWireCipher.FromKey(key, iv8).ProcessBytes(a, 0, a.Length, a, 0);
		ChaChaWireCipher.FromKey(key, iv16).ProcessBytes(b, 0, b.Length, b, 0);

		Assert.That(a, Is.EqualTo(b));
	}

	[Test]
	public void WrongIvLengthIsRejected()
	{
		Assert.Throws<ArgumentException>(() => new ChaChaWireCipher(new byte[32], new byte[7]));
	}
}
