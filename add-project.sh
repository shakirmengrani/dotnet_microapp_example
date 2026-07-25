dotnet new classlib -n $1
dotnet add $1 reference brokerage.Contract
dotnet sln BrokerageWorkspace.slnx add $1/$1.csproj