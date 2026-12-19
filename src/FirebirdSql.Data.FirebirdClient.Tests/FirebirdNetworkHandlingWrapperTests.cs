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

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FirebirdSql.Data.Client.Managed;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[NoServerCategory]
public class FirebirdNetworkHandlingWrapperTests
{
	const int Packets = 400;
	// every this many packets the owner stops halfway and lets the other thread send
	const int PauseEvery = 10;
	const int OutOfBandMarker = 91;
	static readonly byte[] Key = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };
	static readonly byte[] OutOfBandPacket = { 0, 0, 0, OutOfBandMarker, 0, 0, 0, 2 };
	static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);
	static readonly TimeSpan MidWritePause = TimeSpan.FromMilliseconds(2);
	static readonly TimeSpan OutOfBandInterval = TimeSpan.FromTicks(200);

	[TestCase(false, false, false)]
	[TestCase(false, true, false)]
	[TestCase(true, false, false)]
	[TestCase(true, true, false)]
	[TestCase(false, false, true)]
	[TestCase(false, true, true)]
	[TestCase(true, false, true)]
	[TestCase(true, true, true)]
	public async Task OutOfBandPacketsFromAnotherThreadKeepTheStreamIntact(bool compression, bool encryption, bool async)
	{
		// The thread that owns the connection writes and flushes packets while another thread sends out-of-band
		// packets (op_cancel). Every packet must reach the other end whole, through the same compression and
		// encryption state, and the out-of-band packets must not carry what the owner has buffered but not flushed.
		var sent = new MemoryStream();
		var provider = new RecordingDataProvider(sent);
		var sender = new FirebirdNetworkHandlingWrapper(provider);
		if (compression)
			sender.StartCompression();
		if (encryption)
			sender.StartEncryption(Key);

		using (var other = new OutOfBandSender(sender, async))
		{
			// While the owner is in the middle of a write to the network (holding the send lock), give the other thread
			// time to send: without the lock its packet would land inside the owner's.
			var writes = 0;
			provider.MidWrite = () =>
			{
				if (!other.IsCurrentThread && ++writes % PauseEvery == 0)
				{
					var pause = Stopwatch.StartNew();
					while (pause.Elapsed < MidWritePause)
						Thread.Yield();
				}
			};
			other.Start();
			for (var i = 0; i < Packets; i++)
			{
				var length = 1000 + i % 1000;
				var header = new byte[] { (byte)(length >> 24), (byte)(length >> 16), (byte)(length >> 8), (byte)length };
				var body = new byte[length];
				Array.Fill(body, (byte)(1 + i % 250));
				await Write(sender, header, 0, header.Length, async);
				// in pieces, as Xdr writes a packet field by field, stopping halfway now and then until the other thread
				// has sent: its packets go out between two of the owner's, never with the half packet buffered here
				for (var offset = 0; offset < length; offset += 100)
				{
					if (i % PauseEvery == 0 && offset == 500)
						other.WaitForMore();
					await Write(sender, body, offset, Math.Min(100, length - offset), async);
				}
				if (async)
					await sender.FlushAsync();
				else
					sender.Flush();
			}
			other.Stop();
		}

		var receiver = new Receiver(sent.ToArray(), 32 * 1024, compression, encryption);
		var packets = 0;
		var outOfBandBetween = 0;
		while (packets < Packets)
		{
			var value = receiver.ReadInt32();
			if (value == OutOfBandMarker)
			{
				Assert.AreEqual(2, receiver.ReadInt32(), "out-of-band packet torn");
				if (packets > 0)
					outOfBandBetween++;
				continue;
			}
			Assert.AreEqual(1000 + packets % 1000, value, $"packet {packets}: wrong length");
			var body = receiver.ReadExactly(value);
			Assert.IsTrue(Array.TrueForAll(body, b => b == (byte)(1 + packets % 250)), $"packet {packets}: corrupted body");
			packets++;
		}
		// the rest are out-of-band packets sent after the owner's last one, and nothing else
		while (receiver.TryReadInt32() is int marker)
		{
			Assert.AreEqual(OutOfBandMarker, marker);
			Assert.AreEqual(2, receiver.ReadInt32(), "out-of-band packet torn");
		}
		// The owner waited for the other thread in the middle of packets 10, 20..., so at least one out-of-band packet
		// lands in each of those: half of them is a margin for a thread descheduled before it counts what it sent.
		Assert.GreaterOrEqual(outOfBandBetween, (Packets / PauseEvery - 1) / 2);
	}

	[Test]
	public void OutOfBandPacketsFromAnotherThreadDoNotCorruptDecompression()
	{
		// The owner reads a compressed response while another thread sends op_cancel, which compresses on the same
		// wrapper: the two must not share a buffer. A shared buffer is caught only when the two threads really run at
		// the same time: on a single core this test usually passes with the bug present.
		var compressed = new MemoryStream();
		var encoder = new FirebirdNetworkHandlingWrapper(new RecordingDataProvider(compressed));
		encoder.StartCompression();
		for (var i = 0; i < Packets; i++)
		{
			var body = new byte[1000 + i % 1000];
			Array.Fill(body, (byte)(1 + i % 250));
			encoder.Write(body, 0, body.Length);
			encoder.Flush();
		}

		// small chunks: many decompressions, each racing the other thread's compression
		var owner = new Receiver(compressed.ToArray(), 16, compression: true, encryption: false);
		using (var other = new OutOfBandSender(owner.Wrapper, async: false))
		{
			other.Start();
			for (var i = 0; i < Packets; i++)
			{
				var body = owner.ReadExactly(1000 + i % 1000);
				Assert.IsTrue(Array.TrueForAll(body, b => b == (byte)(1 + i % 250)), $"packet {i}: corrupted body");
				if (i % PauseEvery == 0)
					other.WaitForMore();
			}
			other.Stop();
		}
		Assert.IsNull(owner.TryReadInt32());
	}

	[Test]
	public void CancelledFlushAsyncDoesNotLeaveItsPacketForTheNextFlush()
	{
		// A cancelled CommitAsync followed by a rollback: the commit must not go out with the rollback.
		var sent = new MemoryStream();
		var wrapper = new FirebirdNetworkHandlingWrapper(new RecordingDataProvider(sent));
		var commit = new byte[] { 0, 0, 0, 30 };
		var rollback = new byte[] { 0, 0, 0, 31 };
		wrapper.Write(commit, 0, commit.Length);
		Assert.CatchAsync<OperationCanceledException>(async () => await wrapper.FlushAsync(new CancellationToken(true)));
		// taken out of the buffer and not sent: the connection is out of step with the server
		Assert.IsTrue(wrapper.IOFailed);

		wrapper.Write(rollback, 0, rollback.Length);
		wrapper.Flush();
		CollectionAssert.AreEqual(rollback, sent.ToArray());
	}

	[Test]
	public void CancelledSendOutOfBandAsyncSendsNothing()
	{
		// A cancel whose own token is already cancelled: nothing goes out, and the compression and encryption state is
		// left as it was for the packets after it.
		var sent = new MemoryStream();
		var wrapper = new FirebirdNetworkHandlingWrapper(new RecordingDataProvider(sent));
		wrapper.StartCompression();
		wrapper.StartEncryption(Key);
		Assert.CatchAsync<OperationCanceledException>(async () => await wrapper.SendOutOfBandAsync(OutOfBandPacket, new CancellationToken(true)));
		Assert.IsFalse(wrapper.IOFailed);
		Assert.AreEqual(0, sent.Length);

		var packet = new byte[] { 0, 0, 0, 30 };
		wrapper.Write(packet, 0, packet.Length);
		wrapper.Flush();
		var receiver = new Receiver(sent.ToArray(), 32 * 1024, compression: true, encryption: true);
		Assert.AreEqual(30, receiver.ReadInt32());
		Assert.IsNull(receiver.TryReadInt32());
	}

	static ValueTask Write(FirebirdNetworkHandlingWrapper wrapper, byte[] buffer, int offset, int count, bool async)
	{
		if (async)
			return wrapper.WriteAsync(buffer, offset, count);
		wrapper.Write(buffer, offset, count);
		return ValueTask.CompletedTask;
	}

	// Reads a recorded stream through a wrapper, in chunks of at most the given size.
	sealed class Receiver
	{
		readonly ChunkedDataProvider _provider;

		public Receiver(byte[] input, int chunk, bool compression, bool encryption)
		{
			_provider = new ChunkedDataProvider(input, chunk);
			Wrapper = new FirebirdNetworkHandlingWrapper(_provider);
			if (compression)
				Wrapper.StartCompression();
			if (encryption)
				Wrapper.StartEncryption(Key);
		}

		public FirebirdNetworkHandlingWrapper Wrapper { get; }

		// the next four bytes, or null at the end of the input
		public int? TryReadInt32()
		{
			var first = new byte[1];
			// a chunk can decompress to nothing: no bytes means the end only once the input is exhausted
			while (Wrapper.Read(first, 0, 1) == 0)
			{
				if (_provider.Exhausted)
					return null;
			}
			var rest = ReadExactly(3);
			return first[0] << 24 | rest[0] << 16 | rest[1] << 8 | rest[2];
		}

		public int ReadInt32()
		{
			var bytes = ReadExactly(4);
			return bytes[0] << 24 | bytes[1] << 16 | bytes[2] << 8 | bytes[3];
		}

		public byte[] ReadExactly(int count)
		{
			var buffer = new byte[count];
			var read = 0;
			while (read < count)
			{
				var n = Wrapper.Read(buffer, read, count - read);
				if (n == 0 && _provider.Exhausted)
					throw new EndOfStreamException();
				read += n;
			}
			return buffer;
		}
	}

	// Sends out-of-band packets on a dedicated thread, as a cancel from another thread does, until stopped.
	sealed class OutOfBandSender : IDisposable
	{
		readonly FirebirdNetworkHandlingWrapper _wrapper;
		readonly bool _async;
		readonly Thread _thread;
		volatile bool _stop;
		int _sent;
		volatile Exception _error;

		public OutOfBandSender(FirebirdNetworkHandlingWrapper wrapper, bool async)
		{
			_wrapper = wrapper;
			_async = async;
			_thread = new Thread(Run) { IsBackground = true };
		}

		public bool IsCurrentThread => Thread.CurrentThread == _thread;

		// starts the thread and returns once it has sent its first packet
		public void Start()
		{
			_thread.Start();
			WaitForMore();
		}

		public void WaitForMore()
		{
			var before = Volatile.Read(ref _sent);
			var waiting = Stopwatch.StartNew();
			while (Volatile.Read(ref _sent) == before && _error == null)
			{
				if (waiting.Elapsed > WaitLimit)
					Assert.Fail("the other thread sent nothing");
				Thread.Yield();
			}
			if (_error != null)
				throw new InvalidOperationException("the other thread failed", _error);
		}

		public void Stop()
		{
			_stop = true;
			if (!_thread.Join(WaitLimit))
				Assert.Fail("the other thread did not stop");
			if (_error != null)
				throw new InvalidOperationException("the other thread failed", _error);
		}

		public void Dispose()
		{
			_stop = true;
		}

		void Run()
		{
			try
			{
				var clock = Stopwatch.StartNew();
				while (!_stop)
				{
					if (_async)
						_wrapper.SendOutOfBandAsync(OutOfBandPacket).AsTask().GetAwaiter().GetResult();
					else
						_wrapper.SendOutOfBand(OutOfBandPacket);
					Interlocked.Increment(ref _sent);
					// about one every OutOfBandInterval: frequent enough to land in every pause of the owner, without
					// flooding the stream
					var next = clock.Elapsed + OutOfBandInterval;
					while (!_stop && clock.Elapsed < next)
						Thread.Yield();
				}
			}
			catch (Exception ex)
			{
				_error = ex;
			}
		}
	}

	sealed class RecordingDataProvider : IDataProvider
	{
		readonly MemoryStream _stream;

		public RecordingDataProvider(MemoryStream stream)
		{
			_stream = stream;
		}

		// called halfway through every write
		public Action MidWrite { get; set; }

		public int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
		public ValueTask<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default) => throw new NotSupportedException();

		public void Write(byte[] buffer, int offset, int count)
		{
			var half = count / 2;
			Append(buffer, offset, half);
			MidWrite?.Invoke();
			Append(buffer, offset + half, count - half);
		}
		public async ValueTask WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default)
		{
			// as a socket: a cancelled token sends nothing
			cancellationToken.ThrowIfCancellationRequested();
			var half = count / 2;
			Append(buffer, offset, half);
			// as a socket whose send buffer is full
			await Task.Yield();
			MidWrite?.Invoke();
			Append(buffer, offset + half, count - half);
		}

		public void Flush()
		{ }
		public ValueTask FlushAsync(CancellationToken cancellationToken = default) => cancellationToken.IsCancellationRequested ? ValueTask.FromCanceled(cancellationToken) : ValueTask.CompletedTask;

		void Append(byte[] buffer, int offset, int count)
		{
			lock (_stream)
			{
				_stream.Write(buffer, offset, count);
			}
		}
	}

	// Serves a recorded stream in chunks of at most the given size and discards what is written.
	sealed class ChunkedDataProvider : IDataProvider
	{
		readonly byte[] _input;
		readonly int _chunk;
		int _position;

		public ChunkedDataProvider(byte[] input, int chunk)
		{
			_input = input;
			_chunk = chunk;
		}

		public bool Exhausted => _position == _input.Length;

		public int Read(byte[] buffer, int offset, int count)
		{
			var read = Math.Min(Math.Min(count, _chunk), _input.Length - _position);
			Array.Copy(_input, _position, buffer, offset, read);
			_position += read;
			return read;
		}
		public ValueTask<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default) => ValueTask.FromResult(Read(buffer, offset, count));

		public void Write(byte[] buffer, int offset, int count)
		{ }
		public ValueTask WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;

		public void Flush()
		{ }
		public ValueTask FlushAsync(CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
	}
}
