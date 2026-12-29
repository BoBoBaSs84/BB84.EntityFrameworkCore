// Copyright: 2024 Robert Peter Meyer
// License: MIT
//
// This source code is licensed under the MIT license found in the
// LICENSE file in the root directory of this source tree.
using System.Data;

using Microsoft.Data.SqlClient;

namespace BB84.EntityFrameworkCore.Repositories.SqlServer.Extensions;

/// <summary>
/// Represents factory methods for <see cref="SqlParameter"/> instances that need more setup
/// than a constructor call, for use with the <see cref="DatabaseFacadeExtensions"/> methods.
/// </summary>
public static class SqlParameterFactory
{
	/// <summary>
	/// Creates a table-valued parameter for a user-defined table type.
	/// </summary>
	/// <remarks>
	/// The columns of <paramref name="rows"/> are matched to the columns of the table type by
	/// position, not by name. The table type must already exist in the database: EF Core does
	/// not model user-defined table types, so neither migrations nor <c>EnsureCreated</c> create it.
	/// </remarks>
	/// <param name="name">The name of the parameter, with or without the leading <c>@</c>.</param>
	/// <param name="schema">The schema of the user-defined table type.</param>
	/// <param name="typeName">The name of the user-defined table type.</param>
	/// <param name="rows">The rows to pass, in the column order of the table type.</param>
	/// <returns>An input parameter of type <see cref="SqlDbType.Structured"/>.</returns>
	/// <exception cref="ArgumentException">
	/// Thrown when <paramref name="name"/>, <paramref name="schema"/> or <paramref name="typeName"/>
	/// is null or whitespace. The name itself is validated when the parameter is executed.
	/// </exception>
	/// <exception cref="ArgumentNullException">Thrown when <paramref name="rows"/> is null.</exception>
	public static SqlParameter CreateTableValued(string name, string schema, string typeName, DataTable rows)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		ArgumentException.ThrowIfNullOrWhiteSpace(schema);
		ArgumentException.ThrowIfNullOrWhiteSpace(typeName);
		ArgumentNullException.ThrowIfNull(rows);

		return new SqlParameter(name, SqlDbType.Structured)
		{
			TypeName = DatabaseFacadeExtensions.GetObjectToken(schema, typeName),
			Value = rows
		};
	}
}
