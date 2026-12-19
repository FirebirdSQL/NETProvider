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
using System.Threading;
using FirebirdSql.Data.Common;
using FirebirdSql.Data.TestsBase;
using NUnit.Framework;

namespace FirebirdSql.Data.FirebirdClient.Tests;

[NoServerCategory]
public class ExplicitCancellationTests
{
	[Test]
	public void ExceptionFromExplicitCancelDoesNotEscapeTokenCancellation()
	{
		// A token cancelled by a timer (CancelAfter) runs the callback on a timer thread, where this exception
		// would be unhandled and would terminate the process.
		using (var cts = new CancellationTokenSource())
		{
			var called = false;
			using (ExplicitCancellation.Enter(cts.Token, () => { called = true; throw new InvalidOperationException(); }))
			{
				Assert.DoesNotThrow(cts.Cancel);
			}
			Assert.IsTrue(called);
		}
	}
}
