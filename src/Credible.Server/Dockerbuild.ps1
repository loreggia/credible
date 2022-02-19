# Script for testing the docker build
# Build
& docker build -f ./Dockerfile -t loreggia/credible:dev ../..

# Run
# & docker run -it --rm --name credible-dev -e Credible__Authentication__Authority=https://localhost:5063 loreggia/credible:dev
