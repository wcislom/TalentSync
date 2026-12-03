// The implement skill may stop on purpose before the PR, e.g. when the work needs a package the issue body does
// not name. It says why in its last message. That message is based on issue content, so it never goes to the
// logs (they can be public); it goes to the issue instead, where the user who can fix the body reads it.

export function formatNoPullRequestComment(resultText: string): string {
  const reason = resultText.replaceAll('\r\n', '\n').trim();
  const quoted = reason === ''
    ? '> (no message)'
    : reason.split('\n').map((line) => (line === '' ? '>' : `> ${line}`)).join('\n');
  return '**The implement step stopped without a PR.** The agent said:\n\n'
    + `${quoted}\n\n`
    + 'Change the issue body if it needs to (the next run plans again), or run the flow again to retry.\n';
}
