/*
 * Copyright (c) 2026 dev4fun. All rights reserved.
 * Copyright (c) 2009, 2019, Oracle and/or its affiliates. All rights reserved.

 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License, version 2.0,
 * as published by the Free Software Foundation.
 *
 * This program is designed to work with certain software (including
 * but not limited to OpenSSL) that is licensed under separate terms, as
 * designated in a particular file or component or in included license
 * documentation.  The authors of MySQL hereby grant you an additional
 * permission to link the program and your derivative works with the
 * separately licensed software that they have either included with
 * the program or referenced in the documentation.
 * This program is distributed in the hope that it will be useful,  but
 * WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See
 * the GNU General Public License, version 2.0, for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program; if not, write to the Free Software Foundation, Inc.,
 * 51 Franklin St, Fifth Floor, Boston, MA 02110-1301 USA 
 */

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MySQL.SqlStudio
{
  // Bounded, versioned data only. No CLR types are supplied by the other process.
  internal static class InstanceProxy
  {
    private const int ProtocolVersion = 1;
    private const int MaxMessageBytes = 4 * 1024 * 1024;
    private const int MaxArguments = 1024;
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

    internal static byte[] EncodeArguments(string[] arguments)
    {
      if (arguments.Length > MaxArguments)
        throw new InvalidDataException("Too many command line arguments.");
      using (MemoryStream payload = new MemoryStream())
      using (BinaryWriter writer = new BinaryWriter(payload, Utf8, true))
      {
        writer.Write(ProtocolVersion);
        writer.Write(arguments.Length);
        foreach (string argument in arguments)
        {
          byte[] bytes = Utf8.GetBytes(argument);
          if (payload.Length + 4 + bytes.Length > MaxMessageBytes)
            throw new InvalidDataException("Command line arguments exceed the IPC size limit.");
          writer.Write(bytes.Length);
          writer.Write(bytes);
        }
        using (MemoryStream frame = new MemoryStream())
        using (BinaryWriter frameWriter = new BinaryWriter(frame, Utf8, true))
        {
          frameWriter.Write((int)payload.Length);
          frameWriter.Write(payload.ToArray());
          return frame.ToArray();
        }
      }
    }

    internal static async Task<string[]> ReadArgumentsAsync(Stream stream, CancellationToken cancellationToken)
    {
      byte[] header = new byte[4];
      await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
      int size = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(header);
      if (size < 8 || size > MaxMessageBytes)
        throw new InvalidDataException("Invalid single-instance message size.");
      byte[] bytes = new byte[size];
      await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
      using (MemoryStream payload = new MemoryStream(bytes, false))
      using (BinaryReader reader = new BinaryReader(payload, Utf8))
      {
        if (reader.ReadInt32() != ProtocolVersion)
          throw new InvalidDataException("Unsupported single-instance protocol version.");
        int count = reader.ReadInt32();
        if (count < 0 || count > MaxArguments)
          throw new InvalidDataException("Invalid command line argument count.");
        string[] arguments = new string[count];
        for (int i = 0; i < count; i++)
        {
          int length = reader.ReadInt32();
          if (length < 0 || length > payload.Length - payload.Position)
            throw new InvalidDataException("Invalid command line argument length.");
          arguments[i] = Utf8.GetString(reader.ReadBytes(length));
        }
        if (payload.Position != payload.Length)
          throw new InvalidDataException("Unexpected single-instance message data.");
        return arguments;
      }
    }
  }

  public class InstanceCallbackEventArgs : EventArgs
  {
    internal InstanceCallbackEventArgs(bool isFirstInstance, string[] commandLineArgs)
    {
      IsFirstInstance = isFirstInstance;
      CommandLineArgs = commandLineArgs;
    }

    public bool IsFirstInstance { get; private set; }
    public string[] CommandLineArgs { get; private set; }
  }
}
