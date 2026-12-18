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

using System.Collections.Generic;
using System.Linq;
using FirebirdSql.EntityFrameworkCore.Firebird.Design.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Tests.Design;
#pragma warning disable EF1001
public class AnnotationCodeGeneratorTests
{
	[Test]
	public void SharedTableKeyWithTruncatedNameDoesNotGetExplicitColumnName()
	{
		var property = GetTruncatedKeyProperty<SharedTableContext>();
		Assert.AreNotEqual(property.Name, property.GetColumnName());

		var calls = GenerateFluentApiCalls(property);

		CollectionAssert.DoesNotContain(calls, nameof(RelationalPropertyBuilderExtensions.HasColumnName));
	}

	[Test]
	public void NotSharedPropertyWithTruncatedNameKeepsExplicitColumnName()
	{
		var property = GetTruncatedKeyProperty<SeparateTableContext>();
		Assert.AreNotEqual(property.Name, property.GetColumnName());

		var calls = GenerateFluentApiCalls(property);

		CollectionAssert.Contains(calls, nameof(RelationalPropertyBuilderExtensions.HasColumnName));
	}

	[Test]
	public void PropertyMappedOnlyToSplitTableWithTruncatedNameKeepsExplicitColumnName()
	{
		using var db = new SplitTableContext();
		var model = db.GetService<IDesignTimeModel>().Model;
		var property = model.FindEntityType(typeof(SplitRoot)).FindProperty(nameof(SplitRoot.PropertyWithNameLongerThanIdentifierLimit));
		Assert.AreNotEqual(property.Name, property.GetColumnName());

		var calls = default(List<string>);
		Assert.DoesNotThrow(() => calls = GenerateFluentApiCalls(property));

		CollectionAssert.Contains(calls, nameof(RelationalPropertyBuilderExtensions.HasColumnName));
	}

	static List<string> GenerateFluentApiCalls(IProperty property)
	{
		var services = new ServiceCollection();
		new FbDesignTimeServices().ConfigureDesignTimeServices(services);
		var generator = services.BuildServiceProvider().GetRequiredService<IAnnotationCodeGenerator>();
		// the same annotation the snapshot generator adds when column name differs from property name
		var annotations = new Dictionary<string, IAnnotation>
		{
			[RelationalAnnotationNames.ColumnName] = new Annotation(RelationalAnnotationNames.ColumnName, property.GetColumnName()),
		};
		return generator.GenerateFluentApiCalls(property, annotations).Select(x => x.Method).ToList();
	}

	static IProperty GetTruncatedKeyProperty<TContext>() where TContext : DbContext, new()
	{
		using var db = new TContext();
		var model = db.GetService<IDesignTimeModel>().Model;
		return model.GetEntityTypes()
			.SelectMany(x => x.GetProperties())
			.Single(x => x.IsPrimaryKey() && x.IsShadowProperty() && x.Name.Length > 31);
	}

	class SharedTableContext : DbContext
	{
		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
			=> optionsBuilder.UseFirebird("database=localhost:test.fdb");

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<Root>(b =>
			{
				b.ToTable("ROOT");
				b.OwnsOne(x => x.First, first =>
				{
					first.ToTable("ROOT");
					first.OwnsOne(x => x.Second, second =>
					{
						second.ToTable("ROOT");
						second.OwnsOne(x => x.Third, third => third.ToTable("ROOT"));
					});
				});
			});
		}
	}

	class SeparateTableContext : DbContext
	{
		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
			=> optionsBuilder.UseFirebird("database=localhost:test.fdb");

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<Root>(b =>
			{
				b.ToTable("ROOT");
				b.OwnsOne(x => x.First, first =>
				{
					first.ToTable("FIRST");
					first.OwnsOne(x => x.Second, second =>
					{
						second.ToTable("SECOND");
						second.OwnsOne(x => x.Third, third => third.ToTable("THIRD"));
					});
				});
			});
		}
	}

	class SplitTableContext : DbContext
	{
		protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
			=> optionsBuilder.UseFirebird("database=localhost:test.fdb");

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			modelBuilder.Entity<SplitRoot>(b =>
			{
				b.ToTable("ROOT");
				b.SplitToTable("ROOT_EXTRA", t => t.Property(x => x.PropertyWithNameLongerThanIdentifierLimit));
			});
		}
	}

	class SplitRoot
	{
		public int Id { get; set; }
		public int Value { get; set; }
		public int PropertyWithNameLongerThanIdentifierLimit { get; set; }
	}

	class Root
	{
		public int Id { get; set; }
		public FirstLevelOwnedEntity First { get; set; }
	}

	class FirstLevelOwnedEntity
	{
		public int Value { get; set; }
		public SecondLevelOwnedEntity Second { get; set; }
	}

	class SecondLevelOwnedEntity
	{
		public int Value { get; set; }
		public ThirdLevelOwnedEntity Third { get; set; }
	}

	class ThirdLevelOwnedEntity
	{
		public int Value { get; set; }
	}
}
