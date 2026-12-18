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

using System.Collections.Generic;
using System.Reflection;
using FirebirdSql.EntityFrameworkCore.Firebird.Query.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Query.ExpressionTranslators.Internal;

public class FbStringStartsWithTranslator : IMethodCallTranslator
{
	static readonly MethodInfo StartsWithMethod = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), new[] { typeof(string) });
	static readonly MethodInfo StartsWithCharMethod = typeof(string).GetRuntimeMethod(nameof(string.StartsWith), new[] { typeof(char) });

	readonly FbSqlExpressionFactory _fbSqlExpressionFactory;

	public FbStringStartsWithTranslator(FbSqlExpressionFactory fbSqlExpressionFactory)
	{
		_fbSqlExpressionFactory = fbSqlExpressionFactory;
	}

	public SqlExpression Translate(SqlExpression instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments, IDiagnosticsLogger<DbLoggerCategory.Query> logger)
	{
		if (method != StartsWithMethod && method != StartsWithCharMethod)
			return null;

		return TranslateLike(_fbSqlExpressionFactory, instance, arguments[0], startsWith: true);
	}

	internal static SqlExpression TranslateLike(FbSqlExpressionFactory factory, SqlExpression instance, SqlExpression pattern, bool startsWith)
	{
		SqlExpression likePattern;
		if (pattern is SqlConstantExpression constant)
		{
			if (constant.Value == null)
				return factory.Constant(false);

			var escaped = constant.Value.ToString().Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
			likePattern = factory.Constant(startsWith ? escaped + "%" : "%" + escaped);
		}
		else
		{
			pattern = factory.ApplyDefaultTypeMapping(pattern);
			// Escape the escape character first so the escapes introduced for wildcards are not doubled.
			var escaped = Escape(Escape(Escape(pattern, "!", "!!"), "%", "!%"), "_", "!_");
			var wildcard = factory.Constant("%");
			likePattern = startsWith ? factory.Add(escaped, wildcard) : factory.Add(wildcard, escaped);
		}

		return TranslateEscapedLike(factory, instance, likePattern, pattern);

		SqlExpression Escape(SqlExpression value, string search, string replacement)
			=> factory.Function("REPLACE", [value, factory.Constant(search), factory.Constant(replacement)], true, [true, false, false], typeof(string));
	}

	internal static SqlExpression TranslateEscapedLike(FbSqlExpressionFactory factory, SqlExpression instance, SqlExpression pattern, SqlExpression patternToCheck)
		=> factory.AndAlso(factory.Like(instance, pattern, factory.Constant("!")), factory.AndAlso(factory.IsNotNull(instance), factory.IsNotNull(patternToCheck)));
}
