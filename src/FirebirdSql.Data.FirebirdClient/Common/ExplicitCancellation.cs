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
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace FirebirdSql.Data.Common;

internal static class ExplicitCancellation
{
	public static ExplicitCancel Enter(CancellationToken cancellationToken, Action explicitCancel)
	{
		if (cancellationToken.IsCancellationRequested)
		{
			explicitCancel();
			throw new OperationCanceledException(cancellationToken);
		}
		var ctr = cancellationToken.Register(static state => CancelIgnoringErrors((Action)state), explicitCancel);
		return new ExplicitCancel(ctr);
	}

	// The callback runs on the thread that cancels the token. For a token cancelled by a timer (CancelAfter,
	// CancellationTokenSource(TimeSpan)) that is a timer thread, where an exception is unhandled and terminates the
	// process. Cancelling is best effort, and a cancel that fails is dropped: the command learns of a cancel only from
	// the server (isc_cancelled), so it then runs to completion, or fails, as if none had been requested. An I/O
	// failure while sending the cancel still marks the connection as broken.
	static void CancelIgnoringErrors(Action explicitCancel)
	{
		try
		{
			explicitCancel();
		}
		catch (Exception)
		{ }
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	static void ExitExplicitCancel(CancellationTokenRegistration cancellationTokenRegistration)
	{
		cancellationTokenRegistration.Dispose();
	}

	[StructLayout(LayoutKind.Auto)]
	internal readonly struct ExplicitCancel : IDisposable
	{
		readonly CancellationTokenRegistration _cancellationTokenRegistration;

		public ExplicitCancel(CancellationTokenRegistration cancellationTokenRegistration)
		{
			_cancellationTokenRegistration = cancellationTokenRegistration;
		}

		public void Dispose()
		{
			ExitExplicitCancel(_cancellationTokenRegistration);
		}

		public readonly CancellationToken CancellationToken => CancellationToken.None;
	}
}
