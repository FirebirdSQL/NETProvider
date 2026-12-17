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
using System.Linq.Expressions;
using System.Reflection;
using FirebirdSql.EntityFrameworkCore.Firebird.Query.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Query.ExpressionTranslators.Internal;

public class FbDateOnlyMethodTranslator : IMethodCallTranslator
{
	static readonly MethodInfo ToDateTimeMethod = typeof(DateOnly).GetRuntimeMethod(nameof(DateOnly.ToDateTime), [typeof(TimeOnly)]);

	readonly FbSqlExpressionFactory _sqlExpressionFactory;

	public FbDateOnlyMethodTranslator(FbSqlExpressionFactory sqlExpressionFactory)
	{
		_sqlExpressionFactory = sqlExpressionFactory;
	}

	public SqlExpression Translate(SqlExpression instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments, IDiagnosticsLogger<DbLoggerCategory.Query> logger)
	{

		if (method.DeclaringType == typeof(DateOnly) && method.Name == nameof(DateOnly.FromDateTime) && arguments.Count == 1)
		{
			return _sqlExpressionFactory.Convert(arguments[0], typeof(DateOnly));
		}
		if (instance != null && method == ToDateTimeMethod)
		{
			return new SqlBinaryExpression(
				ExpressionType.Add,
				_sqlExpressionFactory.ApplyDefaultTypeMapping(_sqlExpressionFactory.Convert(instance, typeof(DateOnly))),
				_sqlExpressionFactory.ApplyDefaultTypeMapping(_sqlExpressionFactory.Convert(arguments[0], typeof(TimeOnly))),
				typeof(DateTime),
				_sqlExpressionFactory.FindMapping(typeof(DateTime)));
		}

		return null;
	}
}
