// -------------------------------------------------------------------------------
// <copyright file="ConfigStoreSerializationException.cs" company="Xpleria.com">
//   Copyright (c) 2026 Neil Patrao. All rights reserved.
// </copyright>
// -------------------------------------------------------------------------------

namespace Xpleria.LightFrame.Config;

using System;

/// <summary>
/// Thrown by an <see cref="IConfigStoreSerializer"/> when a legacy config store cannot be serialized.
/// </summary>
public sealed class ConfigStoreSerializationException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigStoreSerializationException"/> class.
    /// </summary>
    public ConfigStoreSerializationException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigStoreSerializationException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    public ConfigStoreSerializationException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigStoreSerializationException"/> class.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="innerException">The serializer's exception.</param>
    public ConfigStoreSerializationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
