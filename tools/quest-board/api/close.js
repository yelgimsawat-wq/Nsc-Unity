import { postHandler } from '../lib/session.js';
import { closeQuest, HttpError, QUEST_ID } from '../lib/quests.js';

export default postHandler(async ({ id }, user) => {
  if (typeof id !== 'string' || !QUEST_ID.test(id)) throw new HttpError(422, 'รหัสเควสไม่ถูกต้อง');
  await closeQuest(user.token, user, id);
});
