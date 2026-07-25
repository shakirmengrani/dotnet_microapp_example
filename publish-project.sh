dotnet clean $1 -c release
dotnet publish $1 -p:IsAddon=true -c release