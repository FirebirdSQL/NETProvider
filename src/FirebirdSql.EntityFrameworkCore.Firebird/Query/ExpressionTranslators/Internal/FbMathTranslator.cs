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
using System.Reflection;
using FirebirdSql.EntityFrameworkCore.Firebird.Query.Internal;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Query.ExpressionTranslators.Internal;

public class FbMathTranslator : IMethodCallTranslator
{
	static readonly Dictionary<MethodInfo, string> SupportedMethodTranslations = new Dictionary<MethodInfo, string>
		{
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(decimal) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(double) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(short) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(int) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(long) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(sbyte) }), "ABS" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Abs), new[] { typeof(float) }), "ABS" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Ceiling), new[] { typeof(double) }), "CEILING" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Ceiling), new[] { typeof(decimal) }), "CEILING" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Floor), new[] { typeof(double) }), "FLOOR" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Floor), new[] { typeof(decimal) }), "FLOOR" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Pow), new[] { typeof(double), typeof(double) }), "POWER" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Exp), new[] { typeof(double) }), "EXP" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Log10), new[] { typeof(double) }), "LOG10" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Log), new[] { typeof(double) }), "LN" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sqrt), new[] { typeof(double) }), "SQRT" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Acos), new[] { typeof(double) }), "ACOS" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Asin), new[] { typeof(double) }), "ASIN" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Atan), new[] { typeof(double) }), "ATAN" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Atan2), new[] { typeof(double), typeof(double) }), "ATAN2" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Cos), new[] { typeof(double) }), "COS" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sin), new[] { typeof(double) }), "SIN" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Tan), new[] { typeof(double) }), "TAN" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Asinh), [typeof(double)]), "ASINH" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Cosh), [typeof(double)]), "COSH" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sinh), [typeof(double)]), "SINH" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Tanh), [typeof(double)]), "TANH" },

			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(float) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(long) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(int) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(sbyte) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(double) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(decimal) }), "SIGN" },
			{ typeof(Math).GetRuntimeMethod(nameof(Math.Sign), new[] { typeof(short) }), "SIGN" },
			{ typeof(MathF).GetRuntimeMethod(nameof(MathF.Sign), [typeof(float)]), "SIGN" },
		};

	static readonly Dictionary<MethodInfo, string> FloatMethodTranslations = SupportedMethodTranslations
		.Where(pair => pair.Key.GetParameters().All(parameter => parameter.ParameterType == typeof(double)))
		.ToDictionary(pair => typeof(MathF).GetRuntimeMethod(pair.Key.Name, pair.Key.GetParameters().Select(_ => typeof(float)).ToArray()), pair => pair.Value);

	static readonly HashSet<MethodInfo> TruncateMethodInfos = new HashSet<MethodInfo>
		{
			typeof(Math).GetRuntimeMethod(nameof(Math.Truncate), new[] { typeof(decimal) }),
			typeof(Math).GetRuntimeMethod(nameof(Math.Truncate), new[] { typeof(double) }),
			typeof(MathF).GetRuntimeMethod(nameof(MathF.Truncate), [typeof(float)])
		};

	static readonly HashSet<MethodInfo> RoundMethodInfos = new HashSet<MethodInfo>
		{
			typeof(Math).GetRuntimeMethod(nameof(Math.Round), new[] { typeof(decimal) }),
			typeof(Math).GetRuntimeMethod(nameof(Math.Round), new[] { typeof(double) }),
			typeof(Math).GetRuntimeMethod(nameof(Math.Round), new[] { typeof(decimal), typeof(int) }),
			typeof(Math).GetRuntimeMethod(nameof(Math.Round), new[] { typeof(double), typeof(int) }),
			typeof(MathF).GetRuntimeMethod(nameof(MathF.Round), [typeof(float)]),
			typeof(MathF).GetRuntimeMethod(nameof(MathF.Round), [typeof(float), typeof(int)])
		};

	static readonly MethodInfo LogNewBaseMethod = typeof(Math).GetRuntimeMethod(nameof(Math.Log), new[] { typeof(double), typeof(double) });
	static readonly MethodInfo LogFloatNewBaseMethod = typeof(MathF).GetRuntimeMethod(nameof(MathF.Log), [typeof(float), typeof(float)]);
	static readonly MethodInfo Log2Method = typeof(Math).GetRuntimeMethod(nameof(Math.Log2), [typeof(double)]);
	static readonly MethodInfo Log2FloatMethod = typeof(MathF).GetRuntimeMethod(nameof(MathF.Log2), [typeof(float)]);

	readonly FbSqlExpressionFactory _fbSqlExpressionFactory;

	public FbMathTranslator(FbSqlExpressionFactory fbSqlExpressionFactory)
	{
		_fbSqlExpressionFactory = fbSqlExpressionFactory;
	}

	public SqlExpression Translate(SqlExpression instance, MethodInfo method, IReadOnlyList<SqlExpression> arguments, IDiagnosticsLogger<DbLoggerCategory.Query> logger)
	{
		if (SupportedMethodTranslations.TryGetValue(method, out var sqlFunctionName) || FloatMethodTranslations.TryGetValue(method, out sqlFunctionName))
		{
			return _fbSqlExpressionFactory.Function(sqlFunctionName, arguments, true, arguments.Select(_ => true), method.ReturnType);
		}
		if (TruncateMethodInfos.Contains(method))
		{
			return _fbSqlExpressionFactory.ApplyDefaultTypeMapping(_fbSqlExpressionFactory.Function(
				"TRUNC",
				new[] { _fbSqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]), _fbSqlExpressionFactory.Constant(0) },
				true,
				new[] { true, false },
				method.ReturnType));
		}
		if (RoundMethodInfos.Contains(method))
		{
			var roundArguments = arguments.Count == 1
				? new[] { _fbSqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]), _fbSqlExpressionFactory.Constant(0) }
				: new[] { _fbSqlExpressionFactory.ApplyDefaultTypeMapping(arguments[0]), _fbSqlExpressionFactory.ApplyDefaultTypeMapping(arguments[1]) };
			var nullability = arguments.Count == 1
				? new[] { true, false }
				: new[] { true, true };
			return _fbSqlExpressionFactory.ApplyDefaultTypeMapping(_fbSqlExpressionFactory.Function(
				"ROUND",
				roundArguments,
				true,
				nullability,
				method.ReturnType));
		}
		if (LogNewBaseMethod == method || LogFloatNewBaseMethod == method)
		{
			return _fbSqlExpressionFactory.Function("LOG", arguments.Reverse(), true, arguments.Select(_ => true), method.ReturnType);
		}
		if (method == Log2Method || method == Log2FloatMethod)
			return _fbSqlExpressionFactory.Function("LOG", [_fbSqlExpressionFactory.Constant(2), arguments[0]], true, [false, true], method.ReturnType);

		if (method.DeclaringType == typeof(double) || method.DeclaringType == typeof(float))
		{
			var scale = method.Name switch
			{
				nameof(double.DegreesToRadians) => Math.PI / 180,
				nameof(double.RadiansToDegrees) => 180 / Math.PI,
				_ => (double?)null,
			};
			if (scale is { } factor)
			{
				var multiplier = method.ReturnType == typeof(float)
					? _fbSqlExpressionFactory.Constant((float)factor)
					: _fbSqlExpressionFactory.Constant(factor);
				return _fbSqlExpressionFactory.Multiply(arguments[0], multiplier);
			}
		}
		return null;
	}
}
