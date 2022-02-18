& docker build -f ./Dockerfile -t loreggia/credible:dev ../..
& docker run -it --rm --name credible-dev -e Credible__Authentication__Authority=https://localhost:5063 loreggia/credible:dev
