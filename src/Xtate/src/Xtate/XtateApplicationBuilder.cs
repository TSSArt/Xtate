using System;
using System.Threading.Tasks;
using Xtate.IoC;
using Xtate.IoC.Options;
using Xtate.IoC.Options.DependencyInjection;
using Xtate.Persistence;
using Xtate.Persistence.DependencyInjection;
using IServiceProvider = Xtate.IoC.IServiceProvider;

namespace Xtate;

public class XtateApplicationBuilder
{
	private readonly ServiceCollection _services = [];

	public XtateApplicationBuilder()
	{
		_services.AddModule<XtateModule>();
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

		var extraServicesRequired = xtateApplicationOptions.EnableIocDebug ||
									xtateApplicationOptions.PersistenceLevel != PersistenceLevel.None;

		if (!extraServicesRequired)
		{
			return await serviceProvider.GetRequiredService<XtateApplication>().ConfigureAwait(false);
		}

		try
		{
			var serviceScopeFactory = serviceProvider.GetRequiredServiceSync<IServiceScopeFactory>();

			var extraServiceProvider = serviceScopeFactory.CreateScope(services =>
																	   {
																		   if (xtateApplicationOptions.EnableIocDebug)
																		   {
																			   //services.AddModule<IocDebugModule>();
																		   }

																		   if (xtateApplicationOptions.PersistenceLevel != PersistenceLevel.None)
																		   {
																			   services.AddModule<PersistenceModule>();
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