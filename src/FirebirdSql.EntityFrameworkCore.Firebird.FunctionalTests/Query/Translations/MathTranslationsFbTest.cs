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

//$Authors = Niek Schoemaker (@niekschoemaker), Jiri Cincura (jiri@cincura.net)

using System.Threading.Tasks;
using FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Helpers;
using Microsoft.EntityFrameworkCore.Query.Translations;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Query.Translations;

public class MathTranslationsFbTest : MathTranslationsTestBase<BasicTypesQueryFbFixture>
{
	public MathTranslationsFbTest(BasicTypesQueryFbFixture fixture, ITestOutputHelper testOutputHelper)
		: base(fixture)
	{
		Fixture.TestSqlLoggerFactory.Clear();
		Fixture.TestSqlLoggerFactory.SetTestOutputHelper(testOutputHelper);
	}

	[Fact(Skip = SkipReasons.NotSupportedByProvider)]
	public override Task Acosh()
	{
		return base.Acosh();
	}

	[Fact(Skip = SkipReasons.NotSupportedByProvider)]
	public override Task Atanh()
	{
		return base.Atanh();
	}

	[Fact(Skip = SkipReasons.NotSupportedByProvider)]
	public override Task Round_with_digits_float()
	{
		return base.Round_with_digits_float();
	}

	// Round itself works here, but the where clause (255.1) is not translated correctly (255.09999) due to floating point error
	[Fact(Skip = SkipReasons.NotSupportedByProvider)]
	public override Task Round_with_digits_double()
	{
		return base.Round_with_digits_double();
	}
}
