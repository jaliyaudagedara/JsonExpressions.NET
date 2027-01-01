#!/usr/bin/env bash
# Installs the packages of a folder in a new app, and evaluates an expression in each language.
set -euo pipefail

repository="$(cd "$(dirname "$0")/.." && pwd)"
packages="$(cd "$1" && pwd)"
app="$(mktemp -d)"
trap 'rm -rf "$app"' EXIT

core="$(basename "$packages"/JsonExpressions.NET.Core.*.nupkg .nupkg)"
version="${core#JsonExpressions.NET.Core.}"

cd "$app"
cp "$repository/global.json" .

# Our packages come only from the folder, also when nuget.org or the computer already has this version.
export NUGET_PACKAGES="$app/packages"
cat > nuget.config << CONFIG
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="$packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="packed">
      <package pattern="JsonExpressions.NET.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
CONFIG

dotnet new console --name App --output .
dotnet add package JsonExpressions.NET.JavaScript --version "$version"
dotnet add package JsonExpressions.NET.CSharp --version "$version"

cat > Program.cs << 'CODE'
using System.Text.Json.Nodes;
using JsonExpressions.NET;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.JavaScript;

ExpressionContext expressionContext = new ExpressionContext()
    .WithJson("order", """{ "items": [{ "price": 10.10 }, { "price": 4.50 }] }""");

JsonNode? javaScript = new JsonExpressionEvaluator(new JavaScriptExpressionLanguage())
    .EvaluateJson("""{ "count": "${{ order.items.length }}" }""", expressionContext);
JsonNode? cSharp = new JsonExpressionEvaluator(new CSharpExpressionLanguage())
    .EvaluateJson("""{ "total": "${{ order.items.Sum(item => item.price) }}" }""", expressionContext);

Console.WriteLine($"{javaScript!.ToJsonString()} {cSharp!.ToJsonString()}");
CODE

dotnet build -c Release
output="$(dotnet run -c Release --no-build)"
echo "$output"

if [[ "$output" != '{"count":2} {"total":14.60}' ]]; then
  echo "::error::The app printed another result."
  exit 1
fi

# The analyzer comes with the packages.
cat > Program.cs << 'CODE'
using JsonExpressions.NET;

new ExpressionContext().WithNode("order", "{}");
CODE

output="$(dotnet build -c Release || true)"

if [[ "$output" != *"error JSONEXPR001"* ]]; then
  echo "$output"
  echo "::error::A string for WithNode must be the error JSONEXPR001."
  exit 1
fi

echo "$version works with .NET SDK $(dotnet --version)."
