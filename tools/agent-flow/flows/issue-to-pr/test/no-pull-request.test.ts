import assert from 'node:assert/strict';
import { test } from 'node:test';
import { formatNoPullRequestComment } from '../no-pull-request.ts';

test('the reason is quoted line by line, blank lines kept inside the quote', () => {
  const comment = formatNoPullRequestComment('Stopped: needs PactNet.\r\n\r\nThe body does not name it.\n');
  assert.match(comment, /^\*\*The implement step stopped without a PR\.\*\*/);
  assert.ok(comment.includes('> Stopped: needs PactNet.\n>\n> The body does not name it.\n'));
});

test('an empty message still says that the agent gave no reason', () => {
  assert.ok(formatNoPullRequestComment('  ').includes('> (no message)'));
});
