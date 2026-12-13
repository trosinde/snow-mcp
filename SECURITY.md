# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/snow-mcp/security/advisories/new)
(“Report a vulnerability”). Please do not open a public issue.

Do not copy real session cookies, tokens, instance URLs, ticket numbers or customer data into the report;
placeholders are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Release signing

Regular releases (tags without `-`) are signed with the code signing certificate of Snow MCP Manager. Its public
part is committed as `build/signing/SnowMcp.cer`.

- SHA-1 thumbprint: <set by /setup-repository>
- Valid until: <set by /setup-repository>
