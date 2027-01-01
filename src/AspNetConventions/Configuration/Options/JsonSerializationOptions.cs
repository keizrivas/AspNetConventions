using System;
using System.Collections.Generic;
using System.Reflection;
using AspNetConventions.Core.Abstractions.Contracts;
using AspNetConventions.Core.Converters;
using AspNetConventions.Core.Enums;
using AspNetConventions.Core.Enums.Json;
using AspNetConventions.Core.Hooks;
using AspNetConventions.Serialization.Adapters;
using AspNetConventions.Serialization.Configuration;
using AspNetConventions.Serialization.Resolvers;

namespace AspNetConventions.Configuration.Options
{
    /// <summary>
    /// Provides configuration options for JSON serialization.
    /// </summary>
    public sealed class JsonSerializationOptions : ICloneable
    {
        private IJsonSerializerAdapter? _serializerAdapter;

        // The adapter set explicitly through ConfigureAdapter
        private IJsonSerializerAdapter? _configuredAdapter;
        
        private List<Assembly> _scanAssemblies = [];

        // Escape hatch for serializer-specific needs
        private readonly Dictionary<IJsonSerializerAdapter, Action<object>> _adapterConfigurations = [];

        /// <summary>
        /// Gets or sets whether json serialization is enabled.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        /// <summary>
        /// Gets or sets the casing style for JSON property names.
        /// </summary>
        public CasingStyle CaseStyle { get; set; } = CasingStyle.CamelCase;

        /// <summary>
        /// Gets or sets a custom case converter.
        /// </summary>
        public ICaseConverter? CaseConverter { get; set; }

        /// <summary>
        /// Gets or sets whether the keys of data dictionaries are written unchanged.
        /// </summary>
        /// <value>
        /// <see langword="true"/> to keep the keys; otherwise, <see langword="false"/> to convert them like property
        /// names. The default is <see langword="false"/>.
        /// </value>
        /// <remarks>
        /// Enable it when keys are data, such as codes or identifiers: different keys can be converted to the same name,
        /// for example <c>a_b</c> and <c>aB</c>. The keys of <c>Metadata</c> and of validation errors are part of the
        /// response, so they always follow the naming convention.
        /// </remarks>
        public bool PreserveDictionaryKeys { get; set; }

        /// <summary>
        /// Gets or sets an action to configure per-type JSON rules.
        /// </summary>
        public Action<IJsonTypesConfigurationBuilder>? ConfigureTypes { get; set; }

        /// <summary>
        /// Gets or sets the default ignore condition.
        /// </summary>
        public IgnoreCondition IgnoreCondition { get; set; } = IgnoreCondition.Never;

        /// <summary>
        /// Gets or sets whether property name comparison is case-insensitive.
        /// </summary>
        public bool CaseInsensitive { get; set; }

        /// <summary>
        /// Gets or sets whether to write indented JSON.
        /// </summary>
        public bool WriteIndented { get; set; }

        /// <summary>
        /// Gets or sets the maximum depth for JSON objects.
        /// </summary>
        public int MaxDepth { get; set; }

        /// <summary>
        /// Gets or sets whether to allow trailing commas in JSON.
        /// </summary>
        public bool AllowTrailingCommas { get; set; }

        /// <summary>
        /// Gets or sets how numbers are handled during serialization.
        /// </summary>
        /// <remarks>
        /// This is a flags enum, so values can be combined, for example
        /// <c>NumberHandling.AllowReadingFromString | NumberHandling.AllowNamedFloatingPointLiterals</c>.
        /// </remarks>
        public NumberHandling NumberHandling { get; set; } = NumberHandling.Strict;

        /// <summary>
        /// Gets or sets whether to use string enum converter for enum serialization.
        /// </summary>
        /// <value><see langword="true"/> to convert enums to strings; otherwise, <see langword="false"/> to serialize enums as numbers.</value>
        public bool UseStringEnumConverter { get; set; } = true;

        /// <summary>
        /// Gets the custom JSON converters added to the serializer.
        /// </summary>
        /// <remarks>
        /// Add converters of the type the configured adapter understands, for example
        /// <c>System.Text.Json.Serialization.JsonConverter</c> instances for the default
        /// <see cref="SystemTextJsonAdapter"/>. Converters of other types are ignored by that adapter.
        /// Converters must be added before the serializer options are first created.
        /// </remarks>
        public IList<object> Converters { get; private set; } = new List<object>();

        /// <summary>
        /// Gets or sets the collection of hooks used to customize json serialization behavior.
        /// </summary>
        public JsonSerializationHooks Hooks { get; set; } = new();

        /// <summary>
        /// Scans the specified assemblies for all concrete, non-generic subclasses of
        /// <see cref="JsonTypeConfigurationBase"/> or <see cref="JsonOpenGenericTypeConfiguration{T}"/>
        /// and registers their rules automatically.
        /// </summary>
        /// <param name="assemblies">One or more assemblies to scan.</param>
        public void ScanAssemblies(params Assembly[] assemblies)
        {
            ArgumentNullException.ThrowIfNull(assemblies);
            _scanAssemblies.AddRange(assemblies);
        }

        /// <summary>
        /// Returns the assemblies registered via <see cref="ScanAssemblies"/>.
        /// </summary>
        internal IReadOnlyList<Assembly> AssembliesToScan => _scanAssemblies;

        /// <summary>
        /// Builds the JSON rules that a serializer adapter applies to the types it serializes.
        /// </summary>
        /// <returns>
        /// The rules of the AspNetConventions response types, then the rules of <see cref="ConfigureTypes"/>, then the
        /// rules found by <see cref="ScanAssemblies"/>. A later rule for the same property overrides an earlier one.
        /// </returns>
        /// <remarks>
        /// Use it in a custom <see cref="IJsonSerializerAdapter"/> to produce the same property names, order and ignore
        /// conditions as the built-in System.Text.Json adapter. Each call builds a new snapshot.
        /// </remarks>
        public JsonTypeRulesSnapshot BuildTypeRules()
        {
            var builder = new JsonTypesConfigurationBuilder();

            DefaultJsonTypeRules.Apply(builder);
            ConfigureTypes?.Invoke(builder);

            foreach (var assembly in _scanAssemblies)
            {
                builder.ScanAssembly(assembly);
            }

            return builder.CreateSnapshot();
        }

        /// <summary>
        /// Configures a custom JSON serializer adapter with optional configuration options.
        /// </summary>
        /// <typeparam name="TAdapter">The type of serializer adapter to use.</typeparam>
        /// <typeparam name="TOptions">The type of configuration options for the adapter.</typeparam>
        /// <param name="configure">An optional delegate to configure the adapter options.</param>
        public void ConfigureAdapter<TAdapter, TOptions>(Action<TOptions>? configure = null)
          where TAdapter : IJsonSerializerAdapter
        {
            _serializerAdapter = (IJsonSerializerAdapter)Activator.CreateInstance(
                typeof(TAdapter),
                this,
                configure)!;
            _configuredAdapter = _serializerAdapter;
        }

        /// <summary>
        /// Gets the configured JSON serializer adapter, creating a default one if not configured.
        /// </summary>
        /// <returns>The <see cref="IJsonSerializerAdapter"/> instance.</returns>
        /// <remarks>
        /// If no adapter has been configured via <see cref="ConfigureAdapter{TAdapter, TOptions}"/>,
        /// a <see cref="Serialization.Adapters.SystemTextJsonAdapter"/> will be created by default.
        /// </remarks>
        public IJsonSerializerAdapter GetSerializerAdapter()
        {
            if (_serializerAdapter is not null)
            {
                return _serializerAdapter;
            }

            _serializerAdapter = new SystemTextJsonAdapter(this);
            return _serializerAdapter;
        }

        /// <summary>
        /// Gets the underlying serializer options from the configured adapter.
        /// </summary>
        /// <returns>The serializer options object.</returns>
        public object GetSerializerOptions()
        {
            return GetSerializerAdapter().GetOptions();
        }

        /// <summary>
        /// Gets the converter for JSON names, based on <see cref="CaseConverter"/> and <see cref="CaseStyle"/>.
        /// </summary>
        internal ICaseConverter GetCaseConverter()
        {
            return CaseConverter ?? CaseStyle switch
            {
                CasingStyle.SnakeCase => CaseConverterFactory.CreateSnakeCase(),
                CasingStyle.KebabCase => CaseConverterFactory.CreateKebabCase(),
                CasingStyle.PascalCase => CaseConverterFactory.CreatePascalCase(),
                _ => CaseConverterFactory.CreateCamelCase()
            };
        }

        /// <summary>
        /// Determines whether this instance produces the same serializer configuration as <paramref name="other"/>.
        /// </summary>
        /// <param name="other">The options to compare with.</param>
        /// <returns><see langword="true"/> when both instances configure the serializer the same way.</returns>
        /// <remarks>
        /// Delegates (<see cref="ConfigureTypes"/>, <see cref="Hooks"/>, <see cref="ConfigureAdapter{TAdapter, TOptions}"/>)
        /// cannot be compared by behavior, so they must be the same delegate or adapter instance. Converters and case
        /// converters are compared by type.
        /// </remarks>
        internal bool HasSameSettingsAs(JsonSerializationOptions other)
        {
            ArgumentNullException.ThrowIfNull(other);

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (IsEnabled != other.IsEnabled
                || CaseStyle != other.CaseStyle
                || CaseConverter?.GetType() != other.CaseConverter?.GetType()
                || PreserveDictionaryKeys != other.PreserveDictionaryKeys
                || IgnoreCondition != other.IgnoreCondition
                || CaseInsensitive != other.CaseInsensitive
                || WriteIndented != other.WriteIndented
                || MaxDepth != other.MaxDepth
                || AllowTrailingCommas != other.AllowTrailingCommas
                || NumberHandling != other.NumberHandling
                || UseStringEnumConverter != other.UseStringEnumConverter
                || !Equals(ConfigureTypes, other.ConfigureTypes)
                || !ReferenceEquals(_configuredAdapter, other._configuredAdapter))
            {
                return false;
            }

            if (!Equals(Hooks.ShouldSerializeType, other.Hooks.ShouldSerializeType)
                || !Equals(Hooks.ResolvePropertyName, other.Hooks.ResolvePropertyName)
                || !Equals(Hooks.ShouldSerializeProperty, other.Hooks.ShouldSerializeProperty)
                || !Equals(Hooks.OnTypeResolved, other.Hooks.OnTypeResolved))
            {
                return false;
            }

            if (Converters.Count != other.Converters.Count)
            {
                return false;
            }

            for (var i = 0; i < Converters.Count; i++)
            {
                if (Converters[i]?.GetType() != other.Converters[i]?.GetType())
                {
                    return false;
                }
            }

            if (_scanAssemblies.Count != other._scanAssemblies.Count)
            {
                return false;
            }

            for (var i = 0; i < _scanAssemblies.Count; i++)
            {
                if (!other._scanAssemblies.Contains(_scanAssemblies[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Creates a deep clone of <see cref="JsonSerializationOptions"/> instance.
        /// </summary>
        /// <returns>A new <see cref="JsonSerializationOptions"/> instance with all nested objects cloned.</returns>
        public object Clone()
        {
            var cloned = (JsonSerializationOptions)MemberwiseClone();
            cloned.Converters = [.. Converters];
            cloned.ConfigureTypes = ConfigureTypes;
            cloned._serializerAdapter = _serializerAdapter;
            cloned._scanAssemblies = [.. _scanAssemblies];
            cloned.Hooks = (JsonSerializationHooks)Hooks.Clone();

            return cloned;
        }
    }
}
