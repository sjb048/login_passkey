// src/Application/Exceptions/ConflictException.cs
namespace Passkey.Api.Application.Exceptions;

public sealed class ConflictException(string message) : Exception(message);