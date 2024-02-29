# Script for testing the docker build
docker run -it --rm --name credible-dev `
    -e "Credible__Authentication__Authority=https://localhost:5000" `
    -e "Credible__Database__Provider=Sqlite" `
    -e "Credible__Database__ConnectionString=Data Source=/tmp/ApplicationDbContext.db" `
    -e "Credible__Email__FromAddress=test@credible" `
    -e "Credible__Http__EnableHsts=false" `
    -e "Credible__Http__EnableHttpsRedirection=false" `
    -e "ASPNETCORE_URLS=http://+:80" `
    -e "ASPNETCORE_HTTPS_PORT=" `
    -p 5000:80 `
    loreggia/credible:latest
