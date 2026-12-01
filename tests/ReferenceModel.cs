// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;

namespace OpenRA.FuzzyInference.Validation;

internal readonly record struct SquadInput(double OwnHealth, double EnemyHealth, double Power, double Speed);

internal static class ReferenceModel
{
	const string Common = "OpenRA.Mods.Common.dll";
	const string SquadNamespace = "OpenRA.Mods.Common.Traits.BotModules.Squads.";
	const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
	const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

	// Use a different context for each engine so assemblies with the same name can coexist.
	sealed class EngineContext(string folder) : AssemblyLoadContext
	{
		protected override Assembly? Load(AssemblyName name)
		{
			var path = Path.Combine(folder, name.Name + ".dll");
			return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
		}
	}

	internal static Func<bool, SquadInput, double> OpenLegacy(string engine)
	{
		var folder = Path.GetFullPath(engine);
		CheckHash(folder, Common, "1cf381887df9b52ddfdf6d9fc5f8ab613a9b928ff145103cd3297af5c08cab38");
		CheckHash(folder, "FuzzyLogicLibrary.dll", "5af698056045abc5eaacf6b4f81108152e55489dd157f043ea8ca7a880b61dfa");
		var common = new EngineContext(folder).LoadFromAssemblyPath(Path.Combine(folder, Common));
		var wrapper = common.GetType(SquadNamespace + "AttackOrFleeFuzzy", throwOnError: true)!;
		var evaluateDefault = BindPolicy(wrapper, "Default");
		var evaluateRush = BindPolicy(wrapper, "Rush");
		return (rush, input) => rush ? evaluateRush(input) : evaluateDefault(input);
	}

	internal static Func<bool, SquadInput, double> OpenReplacement(string assemblyPath)
	{
		var path = Path.GetFullPath(assemblyPath);
		using var stream = File.OpenRead(path);
		Console.WriteLine($"Comparison Common SHA-256 {Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant()}");
		var common = new EngineContext(Path.GetDirectoryName(path)!).LoadFromAssemblyPath(path);
		var score = common.GetType(SquadNamespace + "SquadInference", throwOnError: true)!
			.GetMethod("Score", StaticMembers)!
			.CreateDelegate<Func<bool, double, double, double, double, double>>();
		return (rush, input) => score(rush, input.OwnHealth, input.EnemyHealth, input.Power, input.Speed);
	}

	static void CheckHash(string folder, string name, string expected)
	{
		using var stream = File.OpenRead(Path.Combine(folder, name));
		if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(expected, StringComparison.OrdinalIgnoreCase))
			throw new InvalidDataException($"{name} differs from the documented exercise baseline.");
	}

	static Func<SquadInput, double> BindPolicy(Type wrapper, string policy)
	{
		var instance = wrapper.GetField(policy, StaticMembers)!.GetValue(null);
		var engine = wrapper.GetField("fuzzyEngine", InstanceMembers)!.GetValue(instance)!;
		var type = engine.GetType();
		var inputByName = type.GetMethod("InputByName")!;
		var inputs = new[] { "OwnHealth", "EnemyHealth", "RelativeAttackPower", "RelativeSpeed" }
			.Select(name => inputByName.Invoke(engine, [name])!).ToArray();
		var output = type.GetMethod("OutputByName")!.Invoke(engine, ["AttackOrFlee"])!;

		// Close the method over the reference assembly's FuzzyVariable type once.
		// Timed evaluations reuse a typed dictionary and invoke Calculate directly.
		var bind = typeof(ReferenceModel).GetMethod(nameof(Bind), StaticMembers)!
			.MakeGenericMethod(inputByName.ReturnType);
		return (Func<SquadInput, double>)bind.Invoke(null, [engine, inputs, output])!;
	}

	static Func<SquadInput, double> Bind<TVariable>(object engine, object[] inputs, object output) where TVariable : notnull
	{
		var calculate = engine.GetType().GetMethod("Calculate", [typeof(Dictionary<TVariable, double>)])!
			.CreateDelegate<Func<Dictionary<TVariable, double>, Dictionary<TVariable, double>>>(engine);
		var variables = inputs.Cast<TVariable>().ToArray();
		var values = new Dictionary<TVariable, double>(variables.Length);
		var resultKey = (TVariable)output;
		return input =>
		{
			values[variables[0]] = input.OwnHealth;
			values[variables[1]] = input.EnemyHealth;
			values[variables[2]] = input.Power;
			values[variables[3]] = input.Speed;
			return calculate(values)[resultKey];
		};
	}
}
