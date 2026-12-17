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

using System.Threading.Tasks;
using FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Helpers;
using FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.TestUtilities;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.Inheritance;
using Xunit;

namespace FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Query;

public class TPCManyToManyNoTrackingQueryFbTest : TPCManyToManyNoTrackingQueryRelationalTestBase<TPCManyToManyQueryFbFixture>
{
	public TPCManyToManyNoTrackingQueryFbTest(TPCManyToManyQueryFbFixture fixture)
		: base(fixture)
	{ }

	[Theory(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	[MemberData(nameof(IsAsyncData))]
	public override Task Filtered_include_skip_navigation_order_by_skip_take_then_include_skip_navigation_where(bool async)
	{
		return base.Filtered_include_skip_navigation_order_by_skip_take_then_include_skip_navigation_where(async);
	}

	[Theory]
	[MemberData(nameof(IsAsyncData))]
	public override Task Skip_navigation_order_by_single_or_default(bool async)
	{
		return base.Skip_navigation_order_by_single_or_default(async);
	}

	[Theory(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	[MemberData(nameof(IsAsyncData))]
	public override Task Filtered_include_skip_navigation_order_by_skip_take_then_include_skip_navigation_where_EF_Property(bool async)
	{
		return base.Filtered_include_skip_navigation_order_by_skip_take_then_include_skip_navigation_where_EF_Property(async);
	}
}
