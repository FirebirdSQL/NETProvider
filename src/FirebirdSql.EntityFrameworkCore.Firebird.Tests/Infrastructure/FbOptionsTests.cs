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
using FirebirdSql.EntityFrameworkCore.Firebird.Infrastructure;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Tests.Infrastructure;

public class FbOptionsTests
{
	[Test]
	public void MaxIdentifierLengthDefault()
	{
		using var context = new MaxIdentifierLengthContext(null);
		Assert.AreEqual(31, context.Model.GetMaxIdentifierLength());
	}

	[Test]
	public void MaxIdentifierLengthConfigured()
	{
		using var context = new MaxIdentifierLengthContext(o => o.WithMaxIdentifierLength(63));
		Assert.AreEqual(63, context.Model.GetMaxIdentifierLength());
	}

	class MaxIdentifierLengthContext : DbContext
	{
		readonly Action<FbDbContextOptionsBuilder> _fbOptionsAction;

		public MaxIdentifierLengthContext(Action<FbDbContextOptionsBuilder> fbOptionsAction)
		{
			_fbOptionsAction = fbOptionsAction;
		}

		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
			=> optionsBuilder.UseFirebird("database=localhost:_.fdb", _fbOptionsAction);
	}
}
