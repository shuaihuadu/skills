// Copyright (c) {{Company}}. All rights reserved.

global using System.Buffers;
global using System.Collections.Concurrent;
global using System.ComponentModel.DataAnnotations;
global using System.Diagnostics.CodeAnalysis;
global using System.Security.Cryptography;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Serialization;
global using {{FullName}}.Cache.Redis;
global using {{FullName}}.DataIntegrity;
global using {{FullName}}.Encryption;
global using {{FullName}}.Persistence.PostgreSql;
global using {{FullName}}.Queue.Redis;
global using Microsoft.AspNetCore.Identity;
global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;
