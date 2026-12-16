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
using System.Linq;
using FirebirdSql.EntityFrameworkCore.Firebird.Storage.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using NUnit.Framework;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Tests.Storage;

#pragma warning disable EF1001
public class FbTypeMappingSourceTests
{
	[TestCase(typeof(DateOnly), "DATE", typeof(FbDateOnlyTypeMapping))]
	[TestCase(typeof(TimeOnly), "TIME", typeof(FbTimeOnlyTypeMapping))]
	public void FindsMappingForExplicitStoreType(Type clrType, string storeType, Type expectedMappingType)
	{
		using var context = new MappingContext(clrType);
		var mapping = context.GetService<IRelationalTypeMappingSource>().FindMapping(clrType, storeType);
		Assert.AreEqual(expectedMappingType, mapping.GetType());
	}

	[TestCase(typeof(DateOnly), "DATE")]
	[TestCase(typeof(TimeOnly), "TIME")]
	public void DiffsMigrationSnapshotWithExplicitStoreType(Type clrType, string storeType)
	{
		using var context = new MappingContext(clrType);
		var currentModel = context.GetService<IDesignTimeModel>().Model;
		var snapshot = new MappingSnapshot(clrType, storeType).Model;
		var previous = context.GetService<IModelRuntimeInitializer>()
			.Initialize(snapshot, designTime: true)
			.GetRelationalModel();

		// The rename pairs the tables so the differ compares their columns.
		var operations = context.GetService<IMigrationsModelDiffer>().GetDifferences(currentModel.GetRelationalModel(), previous);

		var rename = operations.OfType<RenameTableOperation>().Single();
		Assert.AreEqual("Current", rename.Name);
		Assert.AreEqual("Previous", rename.NewName);
	}

	sealed class MappingContext(Type clrType) : DbContext
	{
		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
			=> optionsBuilder
				.EnableServiceProviderCaching(false)
				.UseFirebird("database=localhost:unused.fdb");

		protected override void OnModelCreating(ModelBuilder modelBuilder)
			=> ConfigureEntity(modelBuilder, clrType, "Current");
	}

	sealed class MappingSnapshot(Type clrType, string storeType) : ModelSnapshot
	{
		protected override void BuildModel(ModelBuilder modelBuilder)
			=> ConfigureEntity(modelBuilder, clrType, "Previous").HasColumnType(storeType);
	}

	static PropertyBuilder ConfigureEntity(ModelBuilder modelBuilder, Type clrType, string table)
	{
		var entity = modelBuilder.Entity("MappingEntity").ToTable(table);
		entity.Property<int>("Id");
		entity.HasKey("Id");
		return entity.Property(typeof(Nullable<>).MakeGenericType(clrType), "Value");
	}
}
#pragma warning restore EF1001
