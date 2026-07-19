// Copyright © 2019-2025 Sergii Artemenko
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
using Serilog;
using Xtate.Core;
using Xtate.IoC;

namespace Xtate;

[Obsolete]
public static class LoggerSerilogExtensions
{
    public static void RegisterSerilogLogger(this IServiceCollection services)
    {
        services.RegisterSerilogLogger(configuration => configuration.WriteTo.Console());
    }

    public static void RegisterSerilogLogger(this IServiceCollection services, Action<LoggerConfiguration> options)
    {
        if (services.IsRegistered<SerilogLogWriter>())
        {
            return;
        }

        services.AddTransient(_ => new SerilogLoggerOptions());
        services.AddImplementation<SerilogLogWriter>().For<ILogWriter>();
    }
}