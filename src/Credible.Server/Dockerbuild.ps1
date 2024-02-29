# Script for testing the docker build
#dotnet publish -c Release -p:PublishProfile=DefaultContainer -p:ContainerImageTag=dev

docker build -f Dockerfile -t loreggia/credible:dev ../..
