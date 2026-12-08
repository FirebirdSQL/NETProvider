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

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.Json;

namespace FirebirdSql.EntityFrameworkCore.Firebird.Storage.Internal;

public class FbDecimalTypeMapping : DecimalTypeMapping
{
	public static new FbDecimalTypeMapping Default { get; } = new("DECIMAL", FbTypeMappingSource.DefaultDecimalPrecision, FbTypeMappingSource.DefaultDecimalScale);

	// The store type is built from precision and scale, so it reflects the configured facets.
	public FbDecimalTypeMapping(string storeType, int precision, int scale)
		: base(new RelationalTypeMappingParameters(
			new CoreTypeMappingParameters(typeof(decimal), jsonValueReaderWriter: JsonDecimalReaderWriter.Instance),
			storeType,
			StoreTypePostfix.PrecisionAndScale,
			System.Data.DbType.Decimal,
			precision: precision,
			scale: scale))
	{ }

	protected FbDecimalTypeMapping(RelationalTypeMappingParameters parameters)
		: base(parameters)
	{ }

	protected override RelationalTypeMapping Clone(RelationalTypeMappingParameters parameters)
		=> new FbDecimalTypeMapping(parameters);
}
