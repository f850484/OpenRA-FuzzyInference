// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Filters;
using BenchmarkDotNet.Running;

namespace OpenRA.FuzzyInference.Validation;

static class Program
{
	static int Main(string[] args)
	{
		var referenceAvailable = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ReferenceModel.ReferenceDirectoryVariable));
		var config = ManualConfig.Create(DefaultConfig.Instance);
		if (!referenceAvailable)
			config.AddFilter(new SimpleFilter(benchmark => benchmark.Descriptor.WorkloadMethod.Name != nameof(SingleInferenceBenchmarks.Original)));

		var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
		return summaries.Any(summary => summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success)) ? 1 : 0;
	}
}
