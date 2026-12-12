# Java

See [Local development](./) for signing in and the project's `credible.json`.

## Maven and Gradle

Wrap the build tool with `run`, so the app it starts has the secrets as environment variables:

```sh
credible run -- ./mvnw spring-boot:run
credible run -- ./gradlew bootRun
credible run -- ./mvnw verify   # integration tests that need the secrets
```

On Windows, `credible run -- mvnw spring-boot:run` finds `mvnw.cmd` in the current directory, like the shell does
(and `gradlew` finds `gradlew.bat`). The app reads them
with `System.getenv("API_KEY")`, or through the framework's configuration.

## Spring Boot

Spring Boot maps environment variables to its properties: `SPRING_DATASOURCE_PASSWORD` sets
`spring.datasource.password` ([relaxed binding](https://docs.spring.io/spring-boot/reference/features/external-config.html#features.external-config.typesafe-configuration-properties.relaxed-binding.environment-variables)).
It also accepts the property's own name as a variable, so a `credible.json` with the properties' names works with `run`
and with the properties file below:

```json
{
  "env": {
    "spring.datasource.password": "MyApp/DbPassword",
    "payment.api-key": "MyApp/PaymentApiKey"
  }
}
```

```sh
credible run -- ./mvnw spring-boot:run
```

### `application-local.properties`

For an IDE that starts the app itself, write the values into a properties file of a `local` profile instead:

```sh
credible export --format properties --out application-local.properties
```

and activate the profile in the IDE's run configuration (`SPRING_PROFILES_ACTIVE=local`, or
`--spring.profiles.active=local`). Spring Boot reads `application-local.properties` from the working directory (or its
`config/` folder), which is the project's root when the IDE or the build tool starts the app.

Write it there, not into `src/main/resources`, which would put the secrets into the built JAR. Add it to `.gitignore`,
and run the command again when a secret changes:

```sh
echo application-local.properties >> .gitignore
```

The `properties` format escapes the values as Java's `Properties.load` reads them, with non-ASCII characters as
`\uXXXX`. Unlike `dotenv` and `shell`, it takes any name, e.g. `spring.datasource.password`.
