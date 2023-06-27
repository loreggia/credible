# Script for testing the docker build
# Build
# & docker build -f ./Dockerfile -t loreggia/credible:dev ../..
dotnet publish -c Release -p:PublishProfile=DefaultContainer -p:ContainerImageTags=dev

# Run
# & docker run -it --rm --name credible-dev -e Credible__Authentication__Authority=https://localhost:5000 loreggia/credible:dev
