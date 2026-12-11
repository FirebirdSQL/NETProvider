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

namespace FirebirdSql.Data.Client.Managed;

/// <summary>
/// ChaCha20 as used by the Firebird wire crypt plugins "ChaCha" (96-bit nonce + 32-bit counter, 16 byte IV)
/// and "ChaCha64" (64-bit nonce + 64-bit counter, 8 byte IV). Key = SHA-256 of the session key.
/// </summary>
sealed class ChaChaWireCipher : IWireCipher
{
	readonly uint[] _state = new uint[16];
	readonly byte[] _block = new byte[64];
	readonly bool _ietf;
	int _position = 64;

	public ChaChaWireCipher(byte[] sessionKey, byte[] iv)
		: this(DeriveKey(sessionKey), iv, true)
	{ }

	// key must be the final 256 bit key
	internal static ChaChaWireCipher FromKey(byte[] key, byte[] iv)
		=> new ChaChaWireCipher(key, iv, true);

	static byte[] DeriveKey(byte[] sessionKey)
	{
		if (sessionKey.Length < 16)
			throw new ArgumentException("Key too short.", nameof(sessionKey));
		using (var sha = SHA256.Create())
			return sha.ComputeHash(sessionKey);
	}

	ChaChaWireCipher(byte[] key, byte[] iv, bool _)
	{
		if (key.Length != 32)
			throw new ArgumentException("Key must be 256 bits.", nameof(key));

		_state[0] = 0x61707865; _state[1] = 0x3320646e; _state[2] = 0x79622d32; _state[3] = 0x6b206574;
		for (var i = 0; i < 8; i++)
			_state[4 + i] = ReadLe(key, i * 4);

		switch (iv.Length)
		{
			case 16: // "ChaCha": 12 byte nonce, 32 bit big-endian counter in the last 4 bytes
				_ietf = true;
				_state[12] = (uint)((iv[12] << 24) | (iv[13] << 16) | (iv[14] << 8) | iv[15]);
				_state[13] = ReadLe(iv, 0);
				_state[14] = ReadLe(iv, 4);
				_state[15] = ReadLe(iv, 8);
				break;
			case 12:
				_ietf = true;
				_state[12] = 0;
				_state[13] = ReadLe(iv, 0);
				_state[14] = ReadLe(iv, 4);
				_state[15] = ReadLe(iv, 8);
				break;
			case 8: // "ChaCha64": 64 bit counter starting at 0
				_ietf = false;
				_state[12] = 0;
				_state[13] = 0;
				_state[14] = ReadLe(iv, 0);
				_state[15] = ReadLe(iv, 4);
				break;
			default:
				throw new ArgumentException("Wrong IV length, need 8, 12 or 16.", nameof(iv));
		}
	}

	public void ProcessBytes(byte[] input, int inOff, int length, byte[] output, int outOff)
	{
		for (var i = 0; i < length; i++)
		{
			if (_position == 64)
				NextBlock();
			output[outOff + i] = (byte)(input[inOff + i] ^ _block[_position++]);
		}
	}

	void NextBlock()
	{
		var x = (uint[])_state.Clone();
		for (var round = 0; round < 10; round++)
		{
			QuarterRound(x, 0, 4, 8, 12);
			QuarterRound(x, 1, 5, 9, 13);
			QuarterRound(x, 2, 6, 10, 14);
			QuarterRound(x, 3, 7, 11, 15);
			QuarterRound(x, 0, 5, 10, 15);
			QuarterRound(x, 1, 6, 11, 12);
			QuarterRound(x, 2, 7, 8, 13);
			QuarterRound(x, 3, 4, 9, 14);
		}
		for (var i = 0; i < 16; i++)
		{
			var v = x[i] + _state[i];
			_block[i * 4] = (byte)v;
			_block[i * 4 + 1] = (byte)(v >> 8);
			_block[i * 4 + 2] = (byte)(v >> 16);
			_block[i * 4 + 3] = (byte)(v >> 24);
		}
		_position = 0;

		if (_ietf)
		{
			if (++_state[12] == 0)
				throw new System.IO.IOException("Connection broken - internal chacha overflow. Reattach to server to proceed.");
		}
		else if (++_state[12] == 0)
		{
			++_state[13];
		}
	}

	static void QuarterRound(uint[] x, int a, int b, int c, int d)
	{
		x[a] += x[b]; x[d] = Rotl(x[d] ^ x[a], 16);
		x[c] += x[d]; x[b] = Rotl(x[b] ^ x[c], 12);
		x[a] += x[b]; x[d] = Rotl(x[d] ^ x[a], 8);
		x[c] += x[d]; x[b] = Rotl(x[b] ^ x[c], 7);
	}

	static uint Rotl(uint v, int n) => (v << n) | (v >> (32 - n));

	static uint ReadLe(byte[] b, int o) => (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24));
}
