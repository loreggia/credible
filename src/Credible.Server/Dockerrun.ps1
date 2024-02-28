# Script for testing the docker build
docker run -it --rm --name credible-dev `
    -e "Credible__Authentication__Authority=https://localhost:5000" `
    -e "Credible__Database__Provider=Sqlite" `
    -e "Credible__Database__ConnectionString=Data Source=/tmp/ApplicationDbContext.db" `
    -e "Credible__Email__FromAddress=test@credible" `
    -e "ASPNETCORE_URLS=http://+:80" `
    -p 5000:80 `
    loreggia/credible:dev
