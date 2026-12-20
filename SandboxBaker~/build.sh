#!/bin/sh
# Builds the library Unity prepares avatars for the Sandbox with, and puts it where Unity loads it from.
cd "$(dirname "$0")" && dotnet build -c Release -v quiet -nologo && cp bin/Release/netstandard2.1/VRChatToSbox.SandboxBaker.dll ../Editor/SandboxBaker.dll.bytes
