// Copyright © 2019-2026 Sergii Artemenko
// 
// This file is part of the Xtate project. <https://xtate.net/>
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as published
// by the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Threading;
using Xtate.Interpreter;
using Xtate.Persistence;

namespace Xtate;

public class XtateApplicationOptions
{
	public PersistenceLevel PersistenceLevel { get; set; } = PersistenceLevel.None;

	public UnhandledErrorBehaviour UnhandledErrorBehaviour { get; set; } = UnhandledErrorBehaviour.DestroyStateMachine;

	public TimeSpan DestroyOnIdleTimeout { get; set; } = Timeout.InfiniteTimeSpan;

	public bool XIncludeAllowed { get; set; } = false;

	public int XIncludeMaxNestingLevel { get; set; } = 16;

	/// <summary>
	///     Directory with the persistence files and folders, used when <see cref="PersistenceLevel" /> is not
	///     <see cref="Persistence.PersistenceLevel.None" />. A relative path is relative to the application base directory.
	///     When empty, state is persisted in memory and does not survive the process.
	/// </summary>
	public string? PersistenceDirectory { get; set; }
}
