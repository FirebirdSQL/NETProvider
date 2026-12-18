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
using System.Linq.Expressions;
using System.Reflection;
using FirebirdSql.EntityFrameworkCore.Firebird.Query.ExpressionTranslators.Internal;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Query.Internal;

public class FbSqlTranslatingExpressionVisitor : RelationalSqlTranslatingExpressionVisitor
{
	static readonly MethodInfo EscapeLikePatternParameterMethod = typeof(FbSqlTranslatingExpressionVisitor).GetRuntimeMethod(
		nameof(ConstructLikePatternParameter),
		[typeof(QueryContext), typeof(string), typeof(bool)]);

	readonly QueryCompilationContext _queryCompilationContext;

	public FbSqlTranslatingExpressionVisitor(RelationalSqlTranslatingExpressionVisitorDependencies dependencies, QueryCompilationContext queryCompilationContext, QueryableMethodTranslatingExpressionVisitor queryableMethodTranslatingExpressionVisitor)
		: base(dependencies, queryCompilationContext, queryableMethodTranslatingExpressionVisitor)
	{
		_queryCompilationContext = queryCompilationContext;
	}

	protected override Expression VisitMethodCall(MethodCallExpression methodCallExpression)
	{
		if (methodCallExpression.Method.DeclaringType == typeof(string)
			&& methodCallExpression.Method.Name is nameof(string.StartsWith) or nameof(string.EndsWith)
			&& methodCallExpression.Object != null
			&& methodCallExpression.Arguments is [var patternExpression]
			&& (patternExpression.Type == typeof(string) || patternExpression.Type == typeof(char))
			&& Visit(patternExpression) is SqlParameterExpression patternParameter
			&& Visit(methodCallExpression.Object) is SqlExpression instance)
		{
			var startsWith = methodCallExpression.Method.Name == nameof(string.StartsWith);
			var lambda = Expression.Lambda(
				Expression.Call(
					EscapeLikePatternParameterMethod,
					QueryCompilationContext.QueryContextParameter,
					Expression.Constant(patternParameter.Name),
					Expression.Constant(startsWith)),
				QueryCompilationContext.QueryContextParameter);
			var runtimeParameter = _queryCompilationContext.RegisterRuntimeParameter(
				$"{patternParameter.Name}_{(startsWith ? "startswith" : "endswith")}",
				lambda);

			var sqlExpressionFactory = (FbSqlExpressionFactory)Dependencies.SqlExpressionFactory;
			instance = sqlExpressionFactory.ApplyDefaultTypeMapping(instance);
			var typeMapping = instance.TypeMapping;
			var escapedPattern = new SqlParameterExpression(runtimeParameter.Name, typeof(string), typeMapping);
			return FbStringStartsWithTranslator.TranslateEscapedLike(sqlExpressionFactory, instance, escapedPattern, escapedPattern);
		}

		return base.VisitMethodCall(methodCallExpression);
	}

	public static string ConstructLikePatternParameter(QueryContext queryContext, string parameterName, bool startsWith)
		=> queryContext.Parameters[parameterName] switch
		{
			null => null,
			string value => startsWith ? EscapeLikePattern(value) + "%" : "%" + EscapeLikePattern(value),
			char value => startsWith ? EscapeLikePattern(value.ToString()) + "%" : "%" + EscapeLikePattern(value.ToString()),
			_ => throw new InvalidOperationException($"Unexpected LIKE pattern parameter type for '{parameterName}'.")
		};

	static string EscapeLikePattern(string value)
		=> value.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");

	protected override Expression VisitUnary(UnaryExpression unaryExpression)
	{
		if (unaryExpression.NodeType == ExpressionType.ArrayLength && unaryExpression.Operand.Type == typeof(byte[]))
		{
			if (!(base.Visit(unaryExpression.Operand) is SqlExpression sqlExpression))
			{
				return null;
			}
			return Dependencies.SqlExpressionFactory.Function("OCTET_LENGTH", new[] { sqlExpression }, true, new[] { true }, typeof(int));
		}
		return base.VisitUnary(unaryExpression);
	}

	public override SqlExpression GenerateGreatest(IReadOnlyList<SqlExpression> expressions, Type resultType)
	{
		var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);
		return Dependencies.SqlExpressionFactory.Function(
		   "MAXVALUE",
		   expressions,
		   nullable: true,
		   Enumerable.Repeat(true, expressions.Count),
		   resultType,
		   resultTypeMapping);
	}

	public override SqlExpression GenerateLeast(IReadOnlyList<SqlExpression> expressions, Type resultType)
	{
		var resultTypeMapping = ExpressionExtensions.InferTypeMapping(expressions);
		return Dependencies.SqlExpressionFactory.Function(
		   "MINVALUE",
		   expressions,
		   nullable: true,
		   Enumerable.Repeat(true, expressions.Count),
		   resultType,
		   resultTypeMapping);
	}
}
