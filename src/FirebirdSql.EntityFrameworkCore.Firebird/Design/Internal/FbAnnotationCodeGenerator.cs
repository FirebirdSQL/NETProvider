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
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Design.Internal;

public class FbAnnotationCodeGenerator : AnnotationCodeGenerator
{
	public FbAnnotationCodeGenerator(AnnotationCodeGeneratorDependencies dependencies)
		: base(dependencies)
	{ }

	public override IReadOnlyList<MethodCallCodeFragment> GenerateFluentApiCalls(IProperty property, IDictionary<string, IAnnotation> annotations)
	{
		// The snapshot generator adds an explicit column name whenever the (default) column name differs from the property name,
		// which is always the case when the name gets truncated to the 31 characters identifier limit. For properties that
		// share the column with the root of a shared table (keys of owned types) that explicit name would break the sharing
		// when the snapshot is loaded back and make the next migration try to drop a column that never existed.
		if (annotations.TryGetValue(RelationalAnnotationNames.ColumnName, out var columnNameAnnotation)
			&& property.FindAnnotation(RelationalAnnotationNames.ColumnName) == null
			&& columnNameAnnotation.Value is string columnName
			&& columnName == property.GetDefaultColumnName()
			&& IsSharedTableRootColumn(property))
		{
			annotations.Remove(RelationalAnnotationNames.ColumnName);
		}

		return base.GenerateFluentApiCalls(property, annotations);
	}

	static bool IsSharedTableRootColumn(IProperty property)
	{
		var storeObject = StoreObjectIdentifier.Create(property.DeclaringType, StoreObjectType.Table);
		return storeObject != null
			&& property.FindSharedStoreObjectRootProperty(storeObject.Value) != null;
	}
}
