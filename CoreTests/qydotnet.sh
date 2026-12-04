#!/bin/bash
# 本机没有系统级 .NET, 借用 Unity 自带的 .NET 8 SDK。用法: 在工程目录里 bash <本脚本> build|test ...
export PATH="/c/Program Files/Unity/Hub/Editor/6000.6.11f1/Editor/Data/DotNetSdk:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
mkdir -p obj/tmp
export TMP="$(cygpath -w "$PWD/obj/tmp")" TEMP="$(cygpath -w "$PWD/obj/tmp")"
exec dotnet "$@"
