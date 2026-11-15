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
using System.Threading.Tasks;
using Xtate.Interpreter;
using Xtate.IoC;
using Xtate.IoC.Options;
using Xtate.IoC.Options.DependencyInjection;
using Xtate.Persistence;
using Xtate.Persistence.DependencyInjection;
using Xtate.Persistence.Services;
using Xtate.Scxml;
using Xtate.StateMachineHost;
using IServiceProvider = Xtate.IoC.IServiceProvider;

namespace Xtate;

public class XtateApplicationBuilder
{
	private readonly ServiceCollection _services = [];

	public XtateApplicationBuilder()
	{
		_services.AddModule<XtateModule>();
		_services.AddSharedImplementation<XtateApplicationOptionsProvider>(SharedWithin.Container)
				 .For<IDestroyOnIdleTimeout>()
				 .For<IUnhandledErrorBehaviour>()
				 .For<IPersistenceOptions>()
				 .For<IXIncludeOptions>()
				 .For<IFileStorageOptions>();
	}

	public XtateApplicationBuilder AddServices(Action<IServiceCollection> addServices)
	{
		addServices(_services);

		return this;
	}

	public XtateApplicationBuilder AddModule<TModule>() where TModule : IModule, new()
	{
		_services.AddModule<TModule>();

		return this;
	}

	public XtateApplicationBuilder Configure<TOptions>(Action<TOptions> setOptions)
	{
		_services.Configure(setOptions);

		return this;
	}

	public async ValueTask<XtateApplication> Start()
	{
		var serviceProvider = _services.BuildProvider();

		var xtateApplicationOptions = GetXtateApplicationOptions(serviceProvider);

		var extraServicesRequired = xtateApplicationOptions.PersistenceLevel != PersistenceLevel.None;

		if (!extraServicesRequired)
		{
			return await serviceProvider.GetRequiredService<XtateApplication>().ConfigureAwait(false);
		}

		try
		{
			var serviceScopeFactory = serviceProvider.GetRequiredServiceSync<IServiceScopeFactory>();

			var extraServiceProvider = serviceScopeFactory.CreateScope(services =>
																	   {
																		   if (xtateApplicationOptions.PersistenceLevel != PersistenceLevel.None)
																		   {
																			   services.AddModule<PersistenceModule>();

																			   if (xtateApplicationOptions.PersistenceDirectory is not null)
																			   {
																				   services.AddImplementation<FileStorageProvider>().For<IStorageProvider>();
																			   }
																		   }
																	   })
														  .ServiceProvider;

			return await extraServiceProvider.GetRequiredService<XtateApplication>().ConfigureAwait(false);
		}
		finally
		{
			await Disposer.DisposeAsync(serviceProvider).ConfigureAwait(false);
		}
	}

	private static XtateApplicationOptions GetXtateApplicationOptions(IServiceProvider serviceProvider)
	{
		var xtateApplicationOptions = serviceProvider.GetServiceSync<XtateApplicationOptions>() ?? new XtateApplicationOptions();

		var configureOptionsEnumerable = serviceProvider.GetServicesSync<IConfigureOptions<XtateApplicationOptions>>();

		foreach (var configureOptions in configureOptionsEnumerable)
		{
			configureOptions.Configure(xtateApplicationOptions);
		}

		return xtateApplicationOptions;
	}
}
