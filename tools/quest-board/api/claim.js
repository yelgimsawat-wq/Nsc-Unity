import { postHandler } from '../lib/session.js';
import { changeOwner, HttpError, QUEST_ID } from '../lib/quests.js';

export default postHandler(async ({ id, action }, user) => {
  if (typeof id !== 'string' || !QUEST_ID.test(id)) throw new HttpError(422, 'รหัสเควสไม่ถูกต้อง');
  if (action !== 'claim' && action !== 'unclaim') throw new HttpError(422, 'action ต้องเป็น claim หรือ unclaim');
  await changeOwner(user.token, user, id, action);
});
