using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.Scaleway.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">
/// The label of the call, one of <c>ScalewayOperations</c>, used in log lines and exception messages.
/// </param>
/// <param name="Path">The absolute path.</param>
/// <param name="Query">The query arguments in clear text.</param>
/// <param name="Body">The JSON text sent as the body, or <see langword="null"/> for none.</param>
internal sealed record ScalewayCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    string? Body)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The absolute path.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static ScalewayCall Get(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new ScalewayCall(HttpMethod.Get, operation, path, query, null);
    }

    /// <summary>
    /// Describes a call that starts something and sends a body.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The absolute path.</param>
    /// <param name="body">The body.</param>
    /// <returns>The call.</returns>
    public static ScalewayCall Post<TBody>(string operation, string path, TBody body)
        where TBody : class
    {
        return new ScalewayCall(HttpMethod.Post, operation, path, [], Serialize(body));
    }

    /// <summary>
    /// Describes a call that changes some fields of something.
    /// </summary>
    /// <typeparam name="TBody">The Wire record that describes the body.</typeparam>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The absolute path.</param>
    /// <param name="body">The body.</param>
    /// <returns>The call.</returns>
    public static ScalewayCall Patch<TBody>(string operation, string path, TBody body)
        where TBody : class
    {
        return new ScalewayCall(HttpMethod.Patch, operation, path, [], Serialize(body));
    }

    /// <summary>
    /// Describes a call that deletes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The absolute path.</param>
    /// <returns>The call.</returns>
    public static ScalewayCall Delete(string operation, string path)
    {
        return new ScalewayCall(HttpMethod.Delete, operation, path, [], null);
    }

    /// <summary>
    /// Writes a body as the JSON text the platform reads, by the type the caller names.
    /// </summary>
    /// <typeparam name="TWire">The Wire record that describes the text.</typeparam>
    /// <param name="wire">The record.</param>
    /// <returns>The JSON text.</returns>
    private static string Serialize<TWire>(TWire wire)
        where TWire : class
    {
        return JsonSerializer.Serialize(wire, ScalewayJson.Options);
    }
}
