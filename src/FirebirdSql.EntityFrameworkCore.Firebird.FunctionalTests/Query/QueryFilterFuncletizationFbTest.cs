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
using System.Collections.Generic;
using System.Linq;
using FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Helpers;
using FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.TestUtilities;
using FirebirdSql.EntityFrameworkCore.Firebird.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.TestUtilities;
using Xunit;

namespace FirebirdSql.EntityFrameworkCore.Firebird.FunctionalTests.Query;

public class QueryFilterFuncletizationFbTest : QueryFilterFuncletizationTestBase<QueryFilterFuncletizationFbTest.QueryFilterFuncletizationFbFixture>
{
	public QueryFilterFuncletizationFbTest(QueryFilterFuncletizationFbFixture fixture)
		: base(fixture)
	{ }

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_complex_expression_is_parameterized()
	{
		base.DbContext_complex_expression_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_field_is_parameterized()
	{
		base.DbContext_field_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_list_is_parameterized()
	{
		base.DbContext_list_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_method_call_chain_is_parameterized()
	{
		base.DbContext_method_call_chain_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_method_call_is_parameterized()
	{
		base.DbContext_method_call_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_property_based_filter_does_not_short_circuit()
	{
		base.DbContext_property_based_filter_does_not_short_circuit();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_property_chain_is_parameterized()
	{
		base.DbContext_property_chain_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_property_is_parameterized()
	{
		base.DbContext_property_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_property_method_call_is_parameterized()
	{
		base.DbContext_property_method_call_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void DbContext_property_parameter_does_not_clash_with_closure_parameter_name()
	{
		base.DbContext_property_parameter_does_not_clash_with_closure_parameter_name();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void EntityTypeConfiguration_DbContext_field_is_parameterized()
	{
		base.EntityTypeConfiguration_DbContext_field_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void EntityTypeConfiguration_DbContext_method_call_is_parameterized()
	{
		base.EntityTypeConfiguration_DbContext_method_call_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void EntityTypeConfiguration_DbContext_property_chain_is_parameterized()
	{
		base.EntityTypeConfiguration_DbContext_property_chain_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void EntityTypeConfiguration_DbContext_property_is_parameterized()
	{
		base.EntityTypeConfiguration_DbContext_property_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Extension_method_DbContext_field_is_parameterized()
	{
		base.Extension_method_DbContext_field_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Extension_method_DbContext_property_chain_is_parameterized()
	{
		base.Extension_method_DbContext_property_chain_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Local_method_DbContext_field_is_parameterized()
	{
		base.Local_method_DbContext_field_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Local_static_method_DbContext_property_is_parameterized()
	{
		base.Local_static_method_DbContext_property_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Local_variable_from_OnModelCreating_can_throw_exception()
	{
		base.Local_variable_from_OnModelCreating_can_throw_exception();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Local_variable_from_OnModelCreating_is_inlined()
	{
		base.Local_variable_from_OnModelCreating_is_inlined();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Method_parameter_is_inlined()
	{
		base.Method_parameter_is_inlined();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Remote_method_DbContext_property_method_call_is_parameterized()
	{
		base.Remote_method_DbContext_property_method_call_is_parameterized();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Static_member_from_dbContext_is_inlined()
	{
		base.Static_member_from_dbContext_is_inlined();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Static_member_from_non_dbContext_is_inlined()
	{
		base.Static_member_from_non_dbContext_is_inlined();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Using_Context_set_method_in_filter_works()
	{
		base.Using_Context_set_method_in_filter_works();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Using_DbSet_in_filter_works()
	{
		base.Using_DbSet_in_filter_works();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Using_multiple_context_in_filter_parametrize_only_current_context()
	{
		base.Using_multiple_context_in_filter_parametrize_only_current_context();
	}

	[Fact(Skip = SkipReasons.RequiresFirebird4, SkipType = typeof(FbTestStore), SkipUnless = nameof(FbTestStore.IsFirebird4OrLater))]
	public override void Using_multiple_entities_with_filters_reuses_parameters()
	{
		base.Using_multiple_entities_with_filters_reuses_parameters();
	}

	public class QueryFilterFuncletizationFbFixture : QueryFilterFuncletizationRelationalFixture
	{
		protected override ITestStoreFactory TestStoreFactory => FbTestStoreFactory.Instance;

		protected override void OnModelCreating(ModelBuilder modelBuilder, DbContext context)
		{
			base.OnModelCreating(modelBuilder, context);
			ModelHelpers.SimpleTableNames(modelBuilder);
			ModelHelpers.SetPrimaryKeyGeneration(modelBuilder, FbValueGenerationStrategy.IdentityColumn);
		}
	}
}
