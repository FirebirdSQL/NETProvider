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

//$Authors = F.D.Castel

using System;
using System.Globalization;
using System.Reflection;
using FirebirdSql.Data.Common;
using FirebirdSql.Data.FirebirdClient;

namespace FirebirdSql.Data.Telemetry;

static class TelemetryHelper
{
	// Firebird 4 and later accept identifiers of up to 63 characters.
	const int MaxIdentifierLength = 63;
	// Binary parameter values are exported as hexadecimal, up to this many bytes.
	const int MaxBinaryParameterLength = 256;

	public static readonly string Version = GetVersion();

	/// <summary>
	/// Returns the <c>db.response.status_code</c> (<see langword="null"/> when the database reported none)
	/// and the <c>error.type</c> of a failed operation.
	/// </summary>
	/// <remarks>
	/// The status code is the SQLSTATE, or the Firebird error code when there is no SQLSTATE.
	/// The error type is the status code, or the full name of the exception type when there is no status code.
	/// </remarks>
	public static (string StatusCode, string ErrorType) ClassifyError(Exception exception)
	{
		var (sqlState, errorCode) = exception switch
		{
			FbException fbException => (fbException.SQLSTATE, fbException.ErrorCode),
			IscException iscException => (iscException.SQLSTATE, iscException.ErrorCode),
			_ => (null, 0),
		};
		var statusCode = !string.IsNullOrEmpty(sqlState)
			? sqlState
			: errorCode != 0
				? errorCode.ToString(CultureInfo.InvariantCulture)
				: null;
		return (statusCode, statusCode ?? exception.GetType().FullName);
	}

	/// <summary>
	/// Returns the command text when it is a procedure name (<c>NAME</c>, <c>"Name"</c> or <c>PACKAGE.NAME</c>),
	/// or <see langword="null"/> when it is anything else, like a statement or a call with arguments.
	/// </summary>
	public static string GetProcedureName(string commandText)
	{
		if (commandText == null)
			return null;

		var text = commandText.AsSpan().Trim();
		var length = ReadIdentifier(text);
		if (length < 0)
			return null;
		if (length < text.Length)
		{
			if (text[length] != '.')
				return null;
			var secondLength = ReadIdentifier(text.Slice(length + 1));
			if (secondLength < 0 || length + 1 + secondLength != text.Length)
				return null;
		}
		return text.Length == commandText.Length ? commandText : text.ToString();
	}

	/// <summary>
	/// Returns the string representation of a parameter value exported to a span,
	/// or <see langword="null"/> when the value is <c>NULL</c> or has no meaningful representation.
	/// </summary>
	public static string FormatParameterValue(object value)
	{
		switch (value)
		{
			case null:
			case DBNull:
				return null;
			case string s:
				return s;
			case byte[] bytes:
				return bytes.Length <= MaxBinaryParameterLength
					? Convert.ToHexString(bytes)
					: Convert.ToHexString(bytes, 0, MaxBinaryParameterLength) + "...";
			case bool b:
				return b ? "true" : "false";
			case DateTime dateTime:
				return dateTime.ToString("O", CultureInfo.InvariantCulture);
			case DateTimeOffset dateTimeOffset:
				return dateTimeOffset.ToString("O", CultureInfo.InvariantCulture);
			case DateOnly dateOnly:
				return dateOnly.ToString("O", CultureInfo.InvariantCulture);
			case TimeOnly timeOnly:
				return timeOnly.ToString("O", CultureInfo.InvariantCulture);
			case TimeSpan timeSpan:
				return timeSpan.ToString("c", CultureInfo.InvariantCulture);
			case Array:
				return null;
			case IFormattable formattable:
				return formattable.ToString(null, CultureInfo.InvariantCulture);
			default:
				return value.ToString();
		}
	}

	// The length of the regular or quoted identifier at the start of the text, or -1 when there is none.
	static int ReadIdentifier(ReadOnlySpan<char> text)
	{
		if (text.IsEmpty)
			return -1;

		if (text[0] == '"')
		{
			var i = 1;
			var length = 0;
			while (i < text.Length)
			{
				if (text[i] == '"')
				{
					if (i + 1 < text.Length && text[i + 1] == '"')
					{
						i += 2;
					}
					else
					{
						return length > 0 ? i + 1 : -1;
					}
				}
				else
				{
					i++;
				}
				if (++length > MaxIdentifierLength)
					return -1;
			}
			return -1;
		}

		if (!char.IsAsciiLetter(text[0]))
			return -1;
		var end = 1;
		while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_' || text[end] == '$'))
		{
			end++;
		}
		return end <= MaxIdentifierLength ? end : -1;
	}

	static string GetVersion()
	{
		var version = typeof(TelemetryHelper).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
		if (version == null)
			return null;
		// Drop the source revision SourceLink appends ("+<commit>").
		var metadataStart = version.IndexOf('+');
		return metadataStart < 0 ? version : version.Substring(0, metadataStart);
	}
}
