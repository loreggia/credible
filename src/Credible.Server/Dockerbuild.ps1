# Script for testing the docker build
#dotnet publish -c Release -p:PublishProfile=DefaultContainer -p:ContainerImageTags=dev

docker build -f Dockerfile ../..
